using Postviora.Api.Common.Entities;
using Postviora.Api.Common.Exceptions;
using Postviora.Api.Features.Posts;
using Postviora.Api.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Postviora.Api.Features.Scheduler;

public class SchedulerService(
    PostvioraDbContext dbContext,
    PostsService postsService,
    GoogleCloudService googleCloudService,
    ILogger<SchedulerService> logger)
{
    public async Task<SchedulerStatusResponse> GetSchedulerStatusAsync(CancellationToken cancellationToken = default)
    {
        var settings = await GetSchedulerSettingsFromDbAsync(cancellationToken);

        var queueItems = await ReadQueueItemsInternalAsync(settings, cancellationToken);

        var total = queueItems.Count;
        var published = queueItems.Count(q => q.Status.Equals("Published", StringComparison.OrdinalIgnoreCase));
        var duplicate = queueItems.Count(q => q.IsDuplicate);
        var pending = queueItems.Count(q => q.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase) && !q.IsDuplicate && q.FileExists);

        DateTimeOffset? nextRunAt = null;
        if (settings.IsEnabled && settings.LastRunAt.HasValue)
        {
            nextRunAt = settings.LastRunAt.Value.AddMinutes(settings.IntervalMinutes);
        }
        else if (settings.IsEnabled)
        {
            nextRunAt = DateTimeOffset.UtcNow;
        }

        string? email = null;
        if (!string.IsNullOrWhiteSpace(settings.GoogleServiceAccountJson))
        {
            try
            {
                var (_, clientEmail) = googleCloudService.CreateCredentialFromJson(settings.GoogleServiceAccountJson);
                email = clientEmail;
            }
            catch
            {
                // Ignore parse error in status response
            }
        }

        return new SchedulerStatusResponse
        {
            IsEnabled = settings.IsEnabled,
            IntervalMinutes = settings.IntervalMinutes,
            LastRunAt = settings.LastRunAt,
            NextRunAt = nextRunAt,
            TotalQueueItems = total,
            PendingItems = pending,
            PublishedItems = published,
            DuplicateItems = duplicate,
            LastExecutionMessage = settings.LastExecutionMessage,
            GoogleSpreadsheetId = settings.GoogleSpreadsheetId ?? string.Empty,
            GoogleSheetName = settings.GoogleSheetName ?? "Sheet1",
            GoogleDriveFolderId = settings.GoogleDriveFolderId ?? string.Empty,
            HasGoogleCredentials = !string.IsNullOrWhiteSpace(settings.GoogleServiceAccountJson),
            GoogleServiceAccountEmail = email,
            IsGoogleConfigured = !string.IsNullOrWhiteSpace(settings.GoogleServiceAccountJson) &&
                                 !string.IsNullOrWhiteSpace(settings.GoogleSpreadsheetId) &&
                                 !string.IsNullOrWhiteSpace(settings.GoogleDriveFolderId)
        };
    }

    public async Task<List<SchedulerQueueItemResponse>> GetAllSchedulerQueueItemsAsync(
        GetAllSchedulerQueueRequest request,
        CancellationToken cancellationToken = default)
    {
        var settings = await GetSchedulerSettingsFromDbAsync(cancellationToken);
        var items = await ReadQueueItemsInternalAsync(settings, cancellationToken);

        if (!string.IsNullOrWhiteSpace(request.StatusFilter) && !request.StatusFilter.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            var filter = request.StatusFilter.Trim().ToLowerInvariant();
            items = filter switch
            {
                "pending" => items.Where(i => i.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase) && !i.IsDuplicate && i.FileExists).ToList(),
                "duplicate" => items.Where(i => i.IsDuplicate).ToList(),
                "published" => items.Where(i => i.Status.Equals("Published", StringComparison.OrdinalIgnoreCase)).ToList(),
                "missing" => items.Where(i => !i.FileExists && !i.Status.Equals("Published", StringComparison.OrdinalIgnoreCase)).ToList(),
                _ => items
            };
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var s = request.Search.Trim().ToLowerInvariant();
            items = items.Where(i => i.ImageName.ToLowerInvariant().Contains(s) ||
                                     (i.Caption != null && i.Caption.ToLowerInvariant().Contains(s)) ||
                                     (i.Tags != null && i.Tags.ToLowerInvariant().Contains(s))).ToList();
        }

        return items;
    }

    private static readonly SemaphoreSlim DispatchLock = new(1, 1);

    public async Task<bool> IsAutomaticDispatchDueAsync(CancellationToken cancellationToken = default)
    {
        var settings = await GetSchedulerSettingsFromDbAsync(cancellationToken);
        return !string.IsNullOrWhiteSpace(settings.GoogleServiceAccountJson) &&
               !string.IsNullOrWhiteSpace(settings.GoogleSpreadsheetId) &&
               !string.IsNullOrWhiteSpace(settings.GoogleDriveFolderId) &&
               SchedulerTiming.IsDispatchDue(settings.IsEnabled, settings.LastRunAt, settings.IntervalMinutes, DateTimeOffset.UtcNow);
    }

    public async Task<TriggerSchedulerRunResponse> ProcessNextQueueItemAsync(
        int? specificRowIndex,
        Guid? userId,
        CancellationToken cancellationToken = default)
    {
        if (!await DispatchLock.WaitAsync(0, cancellationToken))
            return new TriggerSchedulerRunResponse { Message = "A post is already being processed." };

        try
        {
            return await ProcessQueueItemCoreAsync(specificRowIndex, userId, cancellationToken);
        }
        finally
        {
            DispatchLock.Release();
        }
    }

    private async Task<TriggerSchedulerRunResponse> ProcessQueueItemCoreAsync(
        int? specificRowIndex,
        Guid? userId,
        CancellationToken cancellationToken)
    {
        var settings = await GetSchedulerSettingsFromDbAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var automatic = userId is null;
        if (automatic && !SchedulerTiming.IsDispatchDue(settings.IsEnabled, settings.LastRunAt, settings.IntervalMinutes, now))
            return new TriggerSchedulerRunResponse { Message = "No scheduler run is due." };

        if (string.IsNullOrWhiteSpace(settings.GoogleServiceAccountJson) ||
            string.IsNullOrWhiteSpace(settings.GoogleSpreadsheetId) ||
            string.IsNullOrWhiteSpace(settings.GoogleDriveFolderId))
        {
            return new TriggerSchedulerRunResponse
            {
                Success = false,
                Message = "Google Cloud is not configured. Please open Queue Settings to configure your Service Account JSON, Spreadsheet ID, and Drive Folder ID."
            };
        }

        // Record the attempt before calling Drive or Meta, so unavailable or empty queues respect the interval.
        await UpdateSchedulerLastRunAsync("Checking queue for due posts.", cancellationToken);
        var queueItems = await ReadQueueItemsInternalAsync(settings, cancellationToken);
        if (queueItems.Count == 0)
        {
            return new TriggerSchedulerRunResponse
            {
                Success = false,
                Message = "Google Sheet contains no rows or is empty."
            };
        }

        SchedulerQueueItemResponse? targetItem;

        if (specificRowIndex.HasValue)
        {
            targetItem = queueItems.FirstOrDefault(q => q.RowIndex == specificRowIndex.Value);
            if (targetItem == null)
            {
                return new TriggerSchedulerRunResponse
                {
                    Success = false,
                    Message = $"Row index #{specificRowIndex.Value} was not found in the Google Sheet."
                };
            }
        }
        else
        {
            // Pick next pending item that is NOT a duplicate and whose image exists in Google Drive
            targetItem = queueItems.FirstOrDefault(q => q.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase) &&
                                                        !q.IsDuplicate &&
                                                        q.FileExists &&
                                                        SchedulerTiming.IsItemDue(q.ScheduleTime, now, allowUnscheduled: !automatic));

            if (targetItem == null)
            {
                var duplicatePending = queueItems.Count(q => q.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase) && q.IsDuplicate);
                var missingPending = queueItems.Count(q => q.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase) && !q.FileExists);

                var msg = "No eligible posts are due. Automatic posts need a valid scheduled time (IST if no offset is given).";
                if (duplicatePending > 0)
                {
                    msg += $" {duplicatePending} pending item(s) were protected from duplicate posting.";
                }
                if (missingPending > 0)
                {
                    msg += $" {missingPending} item(s) could not be found in Google Drive.";
                }

                await UpdateSchedulerLastRunAsync(msg, cancellationToken);
                return new TriggerSchedulerRunResponse
                {
                    Success = false,
                    Message = msg
                };
            }
        }

        // Individual row triggers use the same duplicate guard as the worker.
        if (targetItem.IsDuplicate || targetItem.Status.Equals("Published", StringComparison.OrdinalIgnoreCase) || targetItem.Status.Equals("PartiallyPublished", StringComparison.OrdinalIgnoreCase))
        {
            var skipMsg = $"Skipped row #{targetItem.RowIndex + 1} ('{targetItem.ImageName}') because it was already published in post history.";
            logger.LogInformation("{SkipMsg}", skipMsg);
            await UpdateSchedulerLastRunAsync(skipMsg, cancellationToken);

            return new TriggerSchedulerRunResponse
            {
                Success = false,
                WasDuplicateSkipped = true,
                ImageName = targetItem.ImageName,
                Message = skipMsg
            };
        }

        if (!targetItem.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase) ||
            !targetItem.FileExists ||
            !SchedulerTiming.IsItemDue(targetItem.ScheduleTime, now, allowUnscheduled: !automatic))
        {
            return new TriggerSchedulerRunResponse { Message = "This row is not pending, its media is missing, or its schedule is invalid or not yet due." };
        }

        try
        {
            // 1. Download image stream from Google Drive to local temp cache
            var cachedFilePath = await googleCloudService.DownloadImageToTempCacheAsync(
                settings.GoogleServiceAccountJson,
                settings.GoogleDriveFolderId,
                targetItem.ImageName,
                cancellationToken);

            // 2. Resolve/register MediaItem entity
            var mediaItemId = await EnsureMediaItemEntityAsync(targetItem.ImageName, cachedFilePath, cancellationToken);

            // 3. Resolve target social accounts
            var targetAccounts = await ResolveTargetAccountsAsync(targetItem.Platforms, cancellationToken);
            if (targetAccounts.Count == 0)
            {
                return new TriggerSchedulerRunResponse
                {
                    Success = false,
                    Message = "No active social accounts found matching platforms: " + (targetItem.Platforms ?? "all")
                };
            }

            // 4. Construct post caption
            var fullCaption = targetItem.Caption ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(targetItem.Tags))
            {
                var formattedTags = string.Join(" ", targetItem.Tags
                    .Split([' ', ',', '#'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Select(t => t.StartsWith('#') ? t : $"#{t}"));

                if (!string.IsNullOrWhiteSpace(formattedTags))
                {
                    fullCaption = string.IsNullOrWhiteSpace(fullCaption) ? formattedTags : $"{fullCaption}\n\n{formattedTags}";
                }
            }

            // 5. Create and dispatch post via PostsService
            var effectiveUserId = userId ?? await GetDefaultAdminUserIdAsync(cancellationToken);
            var createRequest = new CreatePostRequest
            {
                Caption = fullCaption,
                Action = "publish_now",
                TargetAccountIds = targetAccounts.Select(a => a.Id).ToList(),
                MediaItemIds = [mediaItemId]
            };

            var postResult = await postsService.CreatePostAsync(createRequest, effectiveUserId, cancellationToken);

            var publishedCount = postResult.Targets.Count(t => t.Status == "published");
            var anySucceeded = publishedCount > 0;
            var allSucceeded = anySucceeded && publishedCount == postResult.Targets.Count();
            var targetResults = postResult.Targets.Select(t => $"{t.Platform} (@{t.AccountName}): {t.Status}").ToList();

            // 6. Update Google Sheet row status in cloud
            if (anySucceeded)
            {
                try
                {
                    await googleCloudService.UpdateSheetRowStatusAsync(
                        settings.GoogleServiceAccountJson,
                        settings.GoogleSpreadsheetId,
                        settings.GoogleSheetName,
                        targetItem.SheetRowNumber,
                        targetItem.StatusColumnIndex,
                        allSucceeded ? "Published" : "PartiallyPublished",
                        cancellationToken);
                }
                catch (Exception gex)
                {
                    logger.LogWarning(gex, "Post published successfully, but failed to update status cell in Google Sheet");
                }
            }

            var executionMsg = anySucceeded
                ? allSucceeded
                    ? $"Published '{targetItem.ImageName}' to all {publishedCount} target(s)."
                    : $"Published '{targetItem.ImageName}' to {publishedCount}/{postResult.Targets.Count()} targets. Check Post History for failures before retrying."
                : $"Failed publishing '{targetItem.ImageName}': {string.Join(", ", postResult.Targets.Select(t => t.ErrorMessage))}";

            await UpdateSchedulerLastRunAsync(executionMsg, cancellationToken);

            return new TriggerSchedulerRunResponse
            {
                Success = allSucceeded,
                Message = executionMsg,
                PostId = postResult.Id,
                ImageName = targetItem.ImageName,
                Caption = postResult.Caption,
                TargetResults = targetResults
            };
        }
        catch (Exception ex)
        {
            var err = $"Failed processing row #{targetItem.RowIndex + 1} ('{targetItem.ImageName}'): {ex.Message}";
            logger.LogError(ex, "Error processing queue item");
            await UpdateSchedulerLastRunAsync(err, cancellationToken);

            return new TriggerSchedulerRunResponse
            {
                Success = false,
                Message = err
            };
        }
    }

    public async Task<SchedulerStatusResponse> UpdateSchedulerSettingsAsync(
        UpdateSchedulerSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        var existingSettings = await dbContext.AppSettings
            .Where(s => s.Key.StartsWith("Scheduler"))
            .ToDictionaryAsync(s => s.Key, cancellationToken);

        void Upsert(string key, string? value)
        {
            if (value == null) return;
            if (existingSettings.TryGetValue(key, out var entity))
            {
                entity.Value = value;
                entity.UpdatedAt = DateTimeOffset.UtcNow;
            }
            else
            {
                dbContext.AppSettings.Add(new AppSetting
                {
                    Key = key,
                    Value = value,
                    UpdatedAt = DateTimeOffset.UtcNow
                });
            }
        }

        Upsert("SchedulerEnabled", request.IsEnabled ? "true" : "false");
        Upsert("SchedulerIntervalMinutes", request.IntervalMinutes.ToString());

        if (request.GoogleSpreadsheetId != null)
        {
            Upsert("SchedulerGoogleSpreadsheetId", googleCloudService.ExtractSpreadsheetId(request.GoogleSpreadsheetId));
        }

        if (request.GoogleSheetName != null)
        {
            Upsert("SchedulerGoogleSheetName", request.GoogleSheetName.Trim());
        }

        if (request.GoogleDriveFolderId != null)
        {
            Upsert("SchedulerGoogleDriveFolderId", googleCloudService.ExtractDriveFolderId(request.GoogleDriveFolderId));
        }

        if (request.GoogleServiceAccountJson != null)
        {
            Upsert("SchedulerGoogleServiceAccountJson", request.GoogleServiceAccountJson.Trim());
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return await GetSchedulerStatusAsync(cancellationToken);
    }

    public async Task<TestGoogleConnectionResponse> TestGoogleConnectionAsync(
        TestGoogleConnectionRequest request,
        CancellationToken cancellationToken = default)
    {
        var settings = await GetSchedulerSettingsFromDbAsync(cancellationToken);

        var json = !string.IsNullOrWhiteSpace(request.GoogleServiceAccountJson)
            ? request.GoogleServiceAccountJson
            : settings.GoogleServiceAccountJson;

        var sheetId = !string.IsNullOrWhiteSpace(request.GoogleSpreadsheetId)
            ? request.GoogleSpreadsheetId
            : settings.GoogleSpreadsheetId;

        var sheetName = !string.IsNullOrWhiteSpace(request.GoogleSheetName)
            ? request.GoogleSheetName
            : settings.GoogleSheetName;

        var folderId = !string.IsNullOrWhiteSpace(request.GoogleDriveFolderId)
            ? request.GoogleDriveFolderId
            : settings.GoogleDriveFolderId;

        return await googleCloudService.TestConnectionAsync(json, sheetId, sheetName, folderId, cancellationToken);
    }

    private async Task<List<SchedulerQueueItemResponse>> ReadQueueItemsInternalAsync(
        (bool IsEnabled, int IntervalMinutes, DateTimeOffset? LastRunAt, string? LastExecutionMessage, string? GoogleSpreadsheetId, string? GoogleSheetName, string? GoogleDriveFolderId, string? GoogleServiceAccountJson) settings,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(settings.GoogleServiceAccountJson) ||
            string.IsNullOrWhiteSpace(settings.GoogleSpreadsheetId) ||
            string.IsNullOrWhiteSpace(settings.GoogleDriveFolderId))
        {
            return [];
        }

        try
        {
            // 1. Read sheet rows
            var sheetRows = await googleCloudService.ReadSheetRowsAsync(
                settings.GoogleServiceAccountJson,
                settings.GoogleSpreadsheetId,
                settings.GoogleSheetName,
                cancellationToken);

            if (sheetRows.Count == 0) return [];

            // 2. Read drive files for matching
            var driveImages = await googleCloudService.ListDriveImagesAsync(
                settings.GoogleServiceAccountJson,
                settings.GoogleDriveFolderId,
                cancellationToken);

            var driveByName = driveImages.GroupBy(f => f.FileName, StringComparer.OrdinalIgnoreCase)
                .Where(group => group.Count() == 1)
                .ToDictionary(group => group.Key, group => group.Single(), StringComparer.OrdinalIgnoreCase);
            var driveById = driveImages.ToDictionary(f => f.FileId, f => f);

            // 3. Fetch published posts for duplicate detection
            var publishedPosts = await dbContext.Posts
                .AsNoTracking()
                .Where(p => (p.Status == "published" || p.Status == "partially_published") && !p.IsDeleted)
                .Include(p => p.PostMedia).ThenInclude(pm => pm.MediaItem)
                .ToListAsync(cancellationToken);

            var publishedMediaLookup = new Dictionary<string, (Guid PostId, DateTimeOffset PublishedAt)>(StringComparer.OrdinalIgnoreCase);

            foreach (var post in publishedPosts)
            {
                var pubDate = post.PublishedAt ?? post.CreatedAt;
                foreach (var pm in post.PostMedia)
                {
                    if (pm.MediaItem == null) continue;

                    var fn = pm.MediaItem.Filename;
                    if (!string.IsNullOrWhiteSpace(fn) && !publishedMediaLookup.ContainsKey(fn))
                    {
                        publishedMediaLookup[fn] = (post.Id, pubDate);
                    }

                    var cleanName = Path.GetFileName(pm.MediaItem.FilePath);
                    if (!string.IsNullOrWhiteSpace(cleanName) && !publishedMediaLookup.ContainsKey(cleanName))
                    {
                        publishedMediaLookup[cleanName] = (post.Id, pubDate);
                    }
                }
            }

            var results = new List<SchedulerQueueItemResponse>();

            foreach (var row in sheetRows)
            {
                var rawImage = row.ImageName.Trim();
                var cleanName = Path.GetFileName(rawImage).ToLowerInvariant();

                // Check Google Drive file presence
                var fileExists = false;
                string? driveFileId = null;

                if (driveByName.TryGetValue(cleanName, out var foundByName))
                {
                    fileExists = true;
                    driveFileId = foundByName.FileId;
                }
                else if (driveById.TryGetValue(rawImage, out var foundById))
                {
                    fileExists = true;
                    driveFileId = foundById.FileId;
                }

                // Check duplicate post history
                var isDuplicate = publishedMediaLookup.TryGetValue(cleanName, out var dupInfo) ||
                                  publishedMediaLookup.TryGetValue(rawImage, out dupInfo);

                var status = row.Status;
                string? statusDetail = null;

                if (isDuplicate)
                {
                    statusDetail = $"Already published on {dupInfo.PublishedAt:MMM dd, yyyy HH:mm}";
                }
                else if (!fileExists && !status.Equals("Published", StringComparison.OrdinalIgnoreCase))
                {
                    status = "MissingImage";
                    statusDetail = "Not found in Google Drive folder";
                }

                results.Add(new SchedulerQueueItemResponse
                {
                    RowIndex = row.RowIndex,
                    SheetRowNumber = row.SheetRowNumber,
                    StatusColumnIndex = row.StatusColumnIndex,
                    ImageName = row.ImageName,
                    Caption = row.Caption,
                    Tags = row.Tags,
                    Platforms = row.Platforms,
                    ScheduleTime = row.ScheduleTime,
                    Status = status,
                    StatusDetail = statusDetail,
                    IsDuplicate = isDuplicate,
                    DuplicatePostId = isDuplicate ? dupInfo.PostId : null,
                    DuplicatePublishedAt = isDuplicate ? dupInfo.PublishedAt : null,
                    FileExists = fileExists,
                    DriveFileId = driveFileId
                });
            }

            return results;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Failed to read queue from Google Cloud");
            throw;
        }
    }

    private async Task<Guid> EnsureMediaItemEntityAsync(string imageName, string filePath, CancellationToken cancellationToken)
    {
        var filename = Path.GetFileName(imageName);
        var fi = new FileInfo(filePath);
        var ext = Path.GetExtension(filename).ToLowerInvariant();
        var mime = ext switch
        {
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "image/jpeg"
        };

        var newItem = new MediaItem
        {
            Id = Guid.NewGuid(),
            Filename = filename,
            FilePath = filePath,
            FileSizeBytes = fi.Exists ? fi.Length : 0,
            MimeType = mime,
            DiscoveredAt = DateTimeOffset.UtcNow,
            LastScannedAt = DateTimeOffset.UtcNow
        };

        dbContext.MediaItems.Add(newItem);
        await dbContext.SaveChangesAsync(cancellationToken);
        return newItem.Id;
    }

    private async Task<List<SocialAccount>> ResolveTargetAccountsAsync(string? platforms, CancellationToken cancellationToken)
    {
        var activeAccounts = await dbContext.SocialAccounts
            .Where(sa => sa.IsActive && !sa.IsDeleted)
            .ToListAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(platforms) ||
            platforms.Equals("both", StringComparison.OrdinalIgnoreCase) ||
            platforms.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            return activeAccounts;
        }

        var p = platforms.Trim().ToLowerInvariant();
        if (p.Contains("facebook") && p.Contains("instagram"))
        {
            return activeAccounts;
        }
        if (p.Contains("facebook"))
        {
            return activeAccounts.Where(a => a.Platform.Equals("facebook", StringComparison.OrdinalIgnoreCase)).ToList();
        }
        if (p.Contains("instagram"))
        {
            return activeAccounts.Where(a => a.Platform.Equals("instagram", StringComparison.OrdinalIgnoreCase)).ToList();
        }

        return activeAccounts;
    }

    private async Task<Guid> GetDefaultAdminUserIdAsync(CancellationToken cancellationToken)
    {
        var user = await dbContext.Users.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        return user?.Id ?? Guid.Parse("00000000-0000-0000-0000-000000000001");
    }

    private async Task<(bool IsEnabled, int IntervalMinutes, DateTimeOffset? LastRunAt, string? LastExecutionMessage, string? GoogleSpreadsheetId, string? GoogleSheetName, string? GoogleDriveFolderId, string? GoogleServiceAccountJson)> GetSchedulerSettingsFromDbAsync(CancellationToken cancellationToken)
    {
        var settings = await dbContext.AppSettings
            .AsNoTracking()
            .Where(s => s.Key.StartsWith("Scheduler"))
            .ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);

        var enabled = settings.GetValueOrDefault("SchedulerEnabled", "false").Equals("true", StringComparison.OrdinalIgnoreCase);
        var intervalStr = settings.GetValueOrDefault("SchedulerIntervalMinutes", "30");
        var interval = int.TryParse(intervalStr, out var i) ? i : 30;

        DateTimeOffset? lastRun = null;
        if (settings.TryGetValue("SchedulerLastRunAt", out var lr) && DateTimeOffset.TryParse(lr, out var lrd))
        {
            lastRun = lrd;
        }

        var lastMsg = settings.TryGetValue("SchedulerLastExecutionMessage", out var lm) ? lm : null;

        var sheetId = settings.TryGetValue("SchedulerGoogleSpreadsheetId", out var sId) ? sId : null;
        var sheetName = settings.TryGetValue("SchedulerGoogleSheetName", out var sName) ? sName : "Sheet1";
        var folderId = settings.TryGetValue("SchedulerGoogleDriveFolderId", out var fId) ? fId : null;
        var saJson = settings.TryGetValue("SchedulerGoogleServiceAccountJson", out var json) ? json : null;

        return (enabled, interval, lastRun, lastMsg, sheetId, sheetName, folderId, saJson);
    }

    private async Task UpdateSchedulerLastRunAsync(string message, CancellationToken cancellationToken)
    {
        var nowStr = DateTimeOffset.UtcNow.ToString("O");
        var settings = await dbContext.AppSettings
            .Where(s => s.Key == "SchedulerLastRunAt" || s.Key == "SchedulerLastExecutionMessage")
            .ToDictionaryAsync(s => s.Key, cancellationToken);

        if (settings.TryGetValue("SchedulerLastRunAt", out var entity))
        {
            entity.Value = nowStr;
            entity.UpdatedAt = DateTimeOffset.UtcNow;
        }
        else
        {
            dbContext.AppSettings.Add(new AppSetting { Key = "SchedulerLastRunAt", Value = nowStr, UpdatedAt = DateTimeOffset.UtcNow });
        }

        if (settings.TryGetValue("SchedulerLastExecutionMessage", out var msgEntity))
        {
            msgEntity.Value = message;
            msgEntity.UpdatedAt = DateTimeOffset.UtcNow;
        }
        else
        {
            dbContext.AppSettings.Add(new AppSetting { Key = "SchedulerLastExecutionMessage", Value = message, UpdatedAt = DateTimeOffset.UtcNow });
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
