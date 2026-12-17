using System.Text.Json;
using Postviora.Api.Common.Entities;
using Postviora.Api.Common.Exceptions;
using Postviora.Api.Common.Responses;
using Postviora.Api.Features.MediaLibrary;
using Postviora.Api.Features.Scheduler;
using Postviora.Api.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Postviora.Api.Features.Posts;

public class PostsService(
    PostvioraDbContext dbContext,
    IHttpClientFactory httpClientFactory,
    GoogleCloudService googleCloudService,
    ILogger<PostsService> logger)
{
    public async Task<List<SocialAccountOptionResponse>> GetAvailableSocialAccountsAsync(CancellationToken cancellationToken = default)
    {
        var accounts = await dbContext.SocialAccounts
            .Where(sa => sa.IsActive && !sa.IsDeleted)
            .OrderBy(sa => sa.AccountName)
            .ToListAsync(cancellationToken);

        // Check if Facebook account exists or if app_settings has configured Facebook credentials
        var fbAccount = accounts.FirstOrDefault(a => a.Platform.Equals("facebook", StringComparison.OrdinalIgnoreCase));
        var fbSettings = await dbContext.AppSettings
            .AsNoTracking()
            .Where(s => s.Key == "FacebookAccessToken" || s.Key == "FacebookPageId" || s.Key == "FacebookPageName")
            .ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);

        var fbToken = fbSettings.GetValueOrDefault("FacebookAccessToken", string.Empty);
        var fbPageId = fbSettings.GetValueOrDefault("FacebookPageId", string.Empty);
        var fbPageName = fbSettings.GetValueOrDefault("FacebookPageName", "Facebook Page");

        if (fbAccount == null)
        {
            fbAccount = new SocialAccount
            {
                Id = Guid.NewGuid(),
                Platform = "facebook",
                PlatformAccountId = !string.IsNullOrWhiteSpace(fbPageId) ? fbPageId : "facebook_page_pending",
                AccountName = !string.IsNullOrWhiteSpace(fbPageName) ? fbPageName : "Facebook Page",
                Username = !string.IsNullOrWhiteSpace(fbPageName) ? fbPageName : "Facebook Page",
                AccessToken = fbToken,
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow
            };
            dbContext.SocialAccounts.Add(fbAccount);
            await dbContext.SaveChangesAsync(cancellationToken);
            accounts.Add(fbAccount);
        }
        else if (!string.IsNullOrWhiteSpace(fbToken) && fbAccount.AccessToken != fbToken)
        {
            fbAccount.AccessToken = fbToken;
            if (!string.IsNullOrWhiteSpace(fbPageId)) fbAccount.PlatformAccountId = fbPageId;
            if (!string.IsNullOrWhiteSpace(fbPageName)) fbAccount.AccountName = fbPageName;
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return accounts.Select(sa => new SocialAccountOptionResponse
        {
            Id = sa.Id,
            Platform = sa.Platform,
            PlatformAccountId = sa.PlatformAccountId,
            AccountName = sa.AccountName,
            Username = sa.Username,
            IsActive = sa.IsActive
        }).ToList();
    }

    public async Task<PostResponse> CreatePostAsync(CreatePostRequest request, Guid userId, CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        var initialStatus = request.Action switch
        {
            "schedule" => "scheduled",
            "save_draft" => "draft",
            _ => "publishing"
        };

        var post = new Post
        {
            Id = Guid.NewGuid(),
            Caption = request.Caption?.Trim() ?? string.Empty,
            Status = initialStatus,
            ScheduledAt = request.Action == "schedule" ? request.ScheduledAt : null,
            PublishedAt = null,
            CreatedByUserId = userId,
            CreatedAt = now,
            UpdatedAt = now
        };

        // Attach PostMedia
        var order = 0;
        foreach (var mediaId in request.MediaItemIds)
        {
            post.PostMedia.Add(new PostMedia
            {
                PostId = post.Id,
                MediaItemId = mediaId,
                DisplayOrder = order++
            });
        }

        // Attach PostTargets
        var targetAccounts = await dbContext.SocialAccounts
            .Where(sa => request.TargetAccountIds.Contains(sa.Id) && !sa.IsDeleted)
            .ToListAsync(cancellationToken);

        foreach (var sa in targetAccounts)
        {
            post.Targets.Add(new PostTarget
            {
                Id = Guid.NewGuid(),
                PostId = post.Id,
                SocialAccountId = sa.Id,
                Status = "pending",
                CreatedAt = now
            });
        }

        // Execute Immediate Publishing if Action is "publish_now"
        if (request.Action == "publish_now")
        {
            await ExecutePublishNowAsync(post, targetAccounts, cancellationToken);
        }

        dbContext.Posts.Add(post);
        await dbContext.SaveChangesAsync(cancellationToken);

        return await GetPostByIdAsync(post.Id, cancellationToken);
    }

    public async Task<PagedResponse<PostResponse>> GetAllPostsAsync(GetAllPostsRequest request, CancellationToken cancellationToken = default)
    {
        var query = dbContext.Posts
            .AsNoTracking()
            .Include(p => p.PostMedia).ThenInclude(pm => pm.MediaItem)
            .Include(p => p.Targets).ThenInclude(t => t.SocialAccount)
            .Where(p => !p.IsDeleted);

        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            var s = request.Status.Trim().ToLowerInvariant();
            query = query.Where(p => p.Status.ToLower() == s);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var searchPattern = $"%{request.Search.Trim()}%";
            query = query.Where(p => EF.Functions.ILike(p.Caption, searchPattern));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        query = request.SortBy?.ToLowerInvariant() switch
        {
            "date_asc" => query.OrderBy(p => p.CreatedAt),
            _ => query.OrderByDescending(p => p.CreatedAt)
        };

        var items = await query
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        var responses = items.Select(MapToResponse).ToList();
        return PagedResponse<PostResponse>.Create(responses, totalCount, request.Page, request.PageSize);
    }

    public async Task<PostResponse> GetPostByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var post = await dbContext.Posts
            .AsNoTracking()
            .Include(p => p.PostMedia).ThenInclude(pm => pm.MediaItem)
            .Include(p => p.Targets).ThenInclude(t => t.SocialAccount)
            .FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted, cancellationToken);

        if (post == null)
        {
            throw new NotFoundException($"Post with ID '{id}' was not found.");
        }

        return MapToResponse(post);
    }

    private async Task ExecutePublishNowAsync(Post post, List<SocialAccount> accounts, CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(30);

        var allSucceeded = true;
        var anySucceeded = false;

        foreach (var target in post.Targets)
        {
            var account = accounts.FirstOrDefault(a => a.Id == target.SocialAccountId);
            if (account == null) continue;

            target.AttemptCount++;

            try
            {
                (bool Success, string? ExternalPostId, string? ErrorMessage) publishResult;
                var isInstagram = account.Platform.Equals("instagram", StringComparison.OrdinalIgnoreCase);

                if (isInstagram)
                {
                    publishResult = await AttemptInstagramPublishAsync(client, account, post, cancellationToken);
                }
                else
                {
                    publishResult = await AttemptFacebookPublishAsync(client, account, post, cancellationToken);
                }

                if (publishResult.Success)
                {
                    target.Status = "published";
                    target.ExternalPostId = publishResult.ExternalPostId;
                    target.PublishedAt = DateTimeOffset.UtcNow;
                    anySucceeded = true;

                    post.Logs.Add(new PostLog
                    {
                        PostId = post.Id,
                        TargetId = target.Id,
                        Level = "info",
                        Message = $"Published to {account.Platform} (@{account.Username ?? account.AccountName}): ID {publishResult.ExternalPostId}"
                    });
                }
                else
                {
                    target.Status = "failed";
                    target.ErrorMessage = publishResult.ErrorMessage;
                    allSucceeded = false;

                    post.Logs.Add(new PostLog
                    {
                        PostId = post.Id,
                        TargetId = target.Id,
                        Level = "error",
                        Message = $"Failed publishing to {account.Platform} (@{account.Username ?? account.AccountName}): {publishResult.ErrorMessage}"
                    });
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Exception while publishing post {PostId} to target {TargetId}", post.Id, target.Id);
                target.Status = "failed";
                target.ErrorMessage = ex.Message;
                allSucceeded = false;
            }
        }

        if (allSucceeded && anySucceeded)
        {
            post.Status = "published";
            post.PublishedAt = DateTimeOffset.UtcNow;
        }
        else if (anySucceeded)
        {
            post.Status = "partially_published";
            post.PublishedAt = DateTimeOffset.UtcNow;
        }
        else
        {
            post.Status = "failed";
        }
    }

    private async Task<(bool Success, string? ExternalPostId, string? ErrorMessage)> AttemptFacebookPublishAsync(
        HttpClient client,
        SocialAccount account,
        Post post,
        CancellationToken cancellationToken)
    {
        var pageId = account.PlatformAccountId;
        var token = account.AccessToken;

        if (string.IsNullOrWhiteSpace(token))
        {
            return (false, null, "Meta Access Token is missing for Facebook.");
        }

        if (token.StartsWith("IGAA", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogWarning("Cannot publish to Facebook: Current token is an Instagram User Token (IGAA...). Facebook Page Access Token (EAA...) is required.");
            return (false, null, "Meta token is an Instagram-only token (IGAA...). Real Facebook Page publishing requires a Facebook Page Access Token (starts with EAA...) with 'pages_manage_posts' permission and your real Facebook Page ID.");
        }

        // Fetch all attached media items
        var orderedMedia = post.PostMedia.OrderBy(pm => pm.DisplayOrder).ToList();
        var mediaFiles = new List<string>();

        foreach (var pm in orderedMedia)
        {
            var mediaItem = await dbContext.MediaItems
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == pm.MediaItemId, cancellationToken);

            if (mediaItem != null)
            {
                var resolvedPath = await ResolveMediaFilePathAsync(mediaItem, cancellationToken);
                if (!string.IsNullOrWhiteSpace(resolvedPath) && File.Exists(resolvedPath))
                {
                    mediaFiles.Add(resolvedPath);
                }
            }
        }

        // Prevent accidental text-only posts if user attached media but download failed
        if (orderedMedia.Count > 0 && mediaFiles.Count == 0)
        {
            return (false, null, "Could not locate or download the attached image from Google Drive for Facebook.");
        }

        try
        {
            // Case 1: No media -> Publish direct text post to /{pageId}/feed
            if (mediaFiles.Count == 0)
            {
                var feedUrl = $"https://graph.facebook.com/v21.0/{pageId}/feed";
                var feedParams = new Dictionary<string, string>
                {
                    ["message"] = post.Caption ?? string.Empty,
                    ["access_token"] = token
                };
                using var content = new FormUrlEncodedContent(feedParams);
                var response = await client.PostAsync(feedUrl, content, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);

                if (!response.IsSuccessStatusCode)
                {
                    logger.LogWarning("Facebook text publishing failed: {Body}", body);
                    var errorMsg = TryParseMetaError(body) ?? $"Facebook publish failed (HTTP {(int)response.StatusCode}).";
                    return (false, null, errorMsg);
                }

                using var doc = JsonDocument.Parse(body);
                var postId = doc.RootElement.TryGetProperty("id", out var idProp)
                    ? idProp.GetString()
                    : (doc.RootElement.TryGetProperty("post_id", out var pProp) ? pProp.GetString() : Guid.NewGuid().ToString("N"));

                return (true, postId, null);
            }

            // Case 2: Single photo -> Direct multipart binary upload to /{pageId}/photos (Zero 3rd party host dependency!)
            if (mediaFiles.Count == 1)
            {
                var filePath = mediaFiles[0];
                var photoUrl = $"https://graph.facebook.com/v21.0/{pageId}/photos";

                using var form = new MultipartFormDataContent();
                var fileBytes = await File.ReadAllBytesAsync(filePath, cancellationToken);
                var fileContent = new ByteArrayContent(fileBytes);
                var ext = Path.GetExtension(filePath).ToLowerInvariant();
                fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
                    ext is ".png" ? "image/png" : (ext is ".webp" ? "image/webp" : "image/jpeg")
                );

                form.Add(fileContent, "source", Path.GetFileName(filePath));
                form.Add(new StringContent(post.Caption ?? string.Empty), "caption");
                form.Add(new StringContent(token), "access_token");

                var response = await client.PostAsync(photoUrl, form, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);

                if (!response.IsSuccessStatusCode)
                {
                    logger.LogWarning("Facebook single photo upload failed: {Body}", body);
                    var errorMsg = TryParseMetaError(body) ?? $"Facebook photo upload failed (HTTP {(int)response.StatusCode}).";
                    return (false, null, errorMsg);
                }

                using var doc = JsonDocument.Parse(body);
                var postId = doc.RootElement.TryGetProperty("post_id", out var pProp)
                    ? pProp.GetString()
                    : (doc.RootElement.TryGetProperty("id", out var idProp) ? idProp.GetString() : Guid.NewGuid().ToString("N"));

                return (true, postId, null);
            }

            // Case 3: Multiple photos (Album/Carousel multi-photo post)
            // 3.1 Upload each photo as unpublished (published=false) directly via multipart form data
            var uploadedPhotoIds = new List<string>();
            foreach (var filePath in mediaFiles)
            {
                var photoUrl = $"https://graph.facebook.com/v21.0/{pageId}/photos";
                using var form = new MultipartFormDataContent();
                var fileBytes = await File.ReadAllBytesAsync(filePath, cancellationToken);
                var fileContent = new ByteArrayContent(fileBytes);
                var ext = Path.GetExtension(filePath).ToLowerInvariant();
                fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
                    ext is ".png" ? "image/png" : (ext is ".webp" ? "image/webp" : "image/jpeg")
                );

                form.Add(fileContent, "source", Path.GetFileName(filePath));
                form.Add(new StringContent("false"), "published");
                form.Add(new StringContent(token), "access_token");

                var response = await client.PostAsync(photoUrl, form, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);

                if (!response.IsSuccessStatusCode)
                {
                    logger.LogWarning("Facebook multi-photo upload failed for {File}: {Body}", filePath, body);
                    var errorMsg = TryParseMetaError(body) ?? $"Failed uploading photo '{Path.GetFileName(filePath)}'.";
                    return (false, null, errorMsg);
                }

                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("id", out var idProp))
                {
                    var photoId = idProp.GetString();
                    if (!string.IsNullOrWhiteSpace(photoId))
                    {
                        uploadedPhotoIds.Add(photoId);
                    }
                }
            }

            if (uploadedPhotoIds.Count == 0)
            {
                return (false, null, "No photos could be uploaded to Facebook.");
            }

            // 3.2 Publish multi-photo post to /{pageId}/feed attaching all uploaded photos
            var feedUrlMulti = $"https://graph.facebook.com/v21.0/{pageId}/feed";
            var feedParamsMulti = new Dictionary<string, string>
            {
                ["message"] = post.Caption ?? string.Empty,
                ["access_token"] = token
            };

            for (var i = 0; i < uploadedPhotoIds.Count; i++)
            {
                feedParamsMulti[$"attached_media[{i}]"] = $"{{\"media_fbid\":\"{uploadedPhotoIds[i]}\"}}";
            }

            using var feedContentMulti = new FormUrlEncodedContent(feedParamsMulti);
            var feedResponse = await client.PostAsync(feedUrlMulti, feedContentMulti, cancellationToken);
            var feedBody = await feedResponse.Content.ReadAsStringAsync(cancellationToken);

            if (!feedResponse.IsSuccessStatusCode)
            {
                logger.LogWarning("Facebook multi-photo feed post failed: {Body}", feedBody);
                var errorMsg = TryParseMetaError(feedBody) ?? $"Facebook multi-photo publish failed (HTTP {(int)feedResponse.StatusCode}).";
                return (false, null, errorMsg);
            }

            using var feedDoc = JsonDocument.Parse(feedBody);
            var multiPostId = feedDoc.RootElement.TryGetProperty("id", out var mIdProp)
                ? mIdProp.GetString()
                : Guid.NewGuid().ToString("N");

            return (true, multiPostId, null);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Exception during Facebook publishing.");
            return (false, null, ex.Message);
        }
    }

    private async Task<(bool Success, string? ExternalPostId, string? ErrorMessage)> AttemptInstagramPublishAsync(
        HttpClient client,
        SocialAccount account,
        Post post,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(account.AccessToken))
        {
            return (false, null, "Meta Access Token is missing for this account.");
        }

        var igUserId = account.PlatformAccountId;
        var token = account.AccessToken;

        // Resolve first attached media
        var firstPostMedia = post.PostMedia.OrderBy(pm => pm.DisplayOrder).FirstOrDefault();
        string? publicImageUrl = null;

        if (firstPostMedia != null)
        {
            var mediaItem = await dbContext.MediaItems
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == firstPostMedia.MediaItemId, cancellationToken);

            if (mediaItem != null)
            {
                var resolvedPath = await ResolveMediaFilePathAsync(mediaItem, cancellationToken);
                if (!string.IsNullOrWhiteSpace(resolvedPath) && File.Exists(resolvedPath))
                {
                    publicImageUrl = await UploadMediaToPublicUrlAsync(resolvedPath, cancellationToken);
                }
            }
        }

        if (string.IsNullOrWhiteSpace(publicImageUrl))
        {
            return (false, null, "Instagram Graph API requires at least one photo or video asset with an accessible public URL to publish a post.");
        }

        try
        {
            // STEP 1: Create Instagram Media Container
            var containerUrl = $"https://graph.instagram.com/v21.0/{igUserId}/media";
            var containerParams = new Dictionary<string, string>
            {
                ["image_url"] = publicImageUrl,
                ["caption"] = post.Caption ?? string.Empty,
                ["access_token"] = token
            };

            using var containerContent = new FormUrlEncodedContent(containerParams);
            var containerRes = await client.PostAsync(containerUrl, containerContent, cancellationToken);
            var containerBody = await containerRes.Content.ReadAsStringAsync(cancellationToken);

            if (!containerRes.IsSuccessStatusCode)
            {
                logger.LogWarning("Instagram container creation failed: {Body}", containerBody);
                var errorMsg = TryParseMetaError(containerBody) ?? $"Container creation failed (HTTP {(int)containerRes.StatusCode}).";
                return (false, null, errorMsg);
            }

            using var doc = JsonDocument.Parse(containerBody);
            if (!doc.RootElement.TryGetProperty("id", out var idProp))
            {
                return (false, null, "Instagram did not return a container ID.");
            }
            var creationId = idProp.GetString();
            if (string.IsNullOrWhiteSpace(creationId))
            {
                return (false, null, "Instagram returned an empty container ID.");
            }

            logger.LogInformation("Instagram container created: {ContainerId}. Polling readiness...", creationId);

            // STEP 2: Wait for Instagram Media Container to be FINISHED (Ready)
            var isReady = false;
            for (var attempt = 1; attempt <= 12; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var statusUrl = $"https://graph.instagram.com/v21.0/{creationId}?fields=status_code,status&access_token={token}";
                var statusRes = await client.GetAsync(statusUrl, cancellationToken);
                if (statusRes.IsSuccessStatusCode)
                {
                    var statusBody = await statusRes.Content.ReadAsStringAsync(cancellationToken);
                    using var sDoc = JsonDocument.Parse(statusBody);
                    var statusCode = sDoc.RootElement.TryGetProperty("status_code", out var sc) ? sc.GetString() : null;

                    if (string.Equals(statusCode, "FINISHED", StringComparison.OrdinalIgnoreCase))
                    {
                        isReady = true;
                        logger.LogInformation("Instagram container {ContainerId} is FINISHED and ready to publish.", creationId);
                        break;
                    }

                    if (string.Equals(statusCode, "ERROR", StringComparison.OrdinalIgnoreCase))
                    {
                        var errDetail = TryParseMetaError(statusBody) ?? "Instagram processing container encountered an error.";
                        logger.LogWarning("Instagram container {ContainerId} status is ERROR: {Detail}", creationId, errDetail);
                        return (false, null, errDetail);
                    }
                }

                await Task.Delay(1500, cancellationToken);
            }

            if (!isReady)
            {
                logger.LogWarning("Instagram container {ContainerId} timed out waiting for FINISHED status.", creationId);
                return (false, null, "Instagram container processing timed out. Please try again.");
            }

            // STEP 3: Publish the Media Container
            var publishUrl = $"https://graph.instagram.com/v21.0/{igUserId}/media_publish";
            var publishParams = new Dictionary<string, string>
            {
                ["creation_id"] = creationId,
                ["access_token"] = token
            };

            using var publishContent = new FormUrlEncodedContent(publishParams);
            var publishRes = await client.PostAsync(publishUrl, publishContent, cancellationToken);
            var publishBody = await publishRes.Content.ReadAsStringAsync(cancellationToken);

            if (!publishRes.IsSuccessStatusCode)
            {
                logger.LogWarning("Instagram media publish failed: {Body}", publishBody);
                var errorMsg = TryParseMetaError(publishBody) ?? $"Publish failed (HTTP {(int)publishRes.StatusCode}).";
                return (false, null, errorMsg);
            }

            using var pubDoc = JsonDocument.Parse(publishBody);
            var mediaId = pubDoc.RootElement.TryGetProperty("id", out var mProp) ? mProp.GetString() : creationId;

            logger.LogInformation("Instagram post published successfully with live Media ID {MediaId}", mediaId);
            return (true, mediaId, null);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Exception during Instagram Graph API publication.");
            return (false, null, ex.Message);
        }
    }

    private async Task<string?> UploadMediaToPublicUrlAsync(string filePath, CancellationToken cancellationToken)
    {
        if (!File.Exists(filePath))
        {
            logger.LogWarning("File does not exist on disk: {FilePath}", filePath);
            return null;
        }

        var normalizedPath = filePath.Replace('\\', '/');

        // Strategy 1: curl.exe to catbox.moe (Direct HTTPS link, standard Windows utility)
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "curl.exe",
                Arguments = $"-s -F \"reqtype=fileupload\" -F \"fileToUpload=@{normalizedPath}\" https://catbox.moe/user/api.php",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var proc = System.Diagnostics.Process.Start(psi);
            if (proc != null)
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                cts.CancelAfter(TimeSpan.FromSeconds(30));
                var output = await proc.StandardOutput.ReadToEndAsync(cts.Token);
                await proc.WaitForExitAsync(cts.Token);

                output = output?.Trim();
                if (!string.IsNullOrWhiteSpace(output) && output.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                {
                    logger.LogInformation("Public image uploaded via catbox: {Url}", output);
                    return output;
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "curl.exe upload to catbox failed. Trying next strategy...");
        }

        // Strategy 2: curl.exe to uguu.se
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "curl.exe",
                Arguments = $"-s -F \"files[]=@{normalizedPath}\" https://uguu.se/upload.php",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var proc = System.Diagnostics.Process.Start(psi);
            if (proc != null)
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                cts.CancelAfter(TimeSpan.FromSeconds(30));
                var output = await proc.StandardOutput.ReadToEndAsync(cts.Token);
                await proc.WaitForExitAsync(cts.Token);

                if (!string.IsNullOrWhiteSpace(output))
                {
                    using var doc = JsonDocument.Parse(output);
                    if (doc.RootElement.TryGetProperty("files", out var filesProp) && filesProp.GetArrayLength() > 0)
                    {
                        var url = filesProp[0].GetProperty("url").GetString();
                        if (!string.IsNullOrWhiteSpace(url) && url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                        {
                            logger.LogInformation("Public image uploaded via uguu.se: {Url}", url);
                            return url;
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "curl.exe upload to uguu.se failed. Trying HttpClient fallback...");
        }

        // Strategy 3: HttpClient to uguu.se
        try
        {
            var client = httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(45);
            client.DefaultRequestHeaders.UserAgent.Clear();
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");

            using var form = new MultipartFormDataContent();
            var fileBytes = await File.ReadAllBytesAsync(filePath, cancellationToken);
            var fileContent = new ByteArrayContent(fileBytes);
            var ext = Path.GetExtension(filePath).ToLowerInvariant();
            fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
                ext is ".png" ? "image/png" : "image/jpeg"
            );
            form.Add(fileContent, "files[]", Path.GetFileName(filePath));

            var response = await client.PostAsync("https://uguu.se/upload.php", form, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("files", out var filesProp) && filesProp.GetArrayLength() > 0)
                {
                    var url = filesProp[0].GetProperty("url").GetString();
                    if (!string.IsNullOrWhiteSpace(url) && url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                    {
                        logger.LogInformation("Public image uploaded via HttpClient to uguu.se: {Url}", url);
                        return url;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "HttpClient fallback failed.");
        }

        return null;
    }

    private static string? TryParseMetaError(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("error", out var err))
            {
                var msg = err.TryGetProperty("message", out var m) ? m.GetString() : null;
                var userMsg = err.TryGetProperty("error_user_msg", out var um) ? um.GetString() : null;
                var userTitle = err.TryGetProperty("error_user_title", out var ut) ? ut.GetString() : null;

                if (!string.IsNullOrWhiteSpace(userMsg))
                {
                    return !string.IsNullOrWhiteSpace(userTitle)
                        ? $"{userTitle}: {userMsg}"
                        : $"{msg} - {userMsg}";
                }

                return msg;
            }
        }
        catch
        {
        }
        return null;
    }

    private async Task<string?> ResolveMediaFilePathAsync(MediaItem mediaItem, CancellationToken cancellationToken)
    {
        if (mediaItem.FilePath.StartsWith("gdrive://", StringComparison.OrdinalIgnoreCase))
        {
            var settings = await dbContext.AppSettings
                .AsNoTracking()
                .Where(s => s.Key == "GoogleDriveFolderId" || s.Key == "GoogleServiceAccountJson" ||
                            s.Key == "SchedulerGoogleDriveFolderId" || s.Key == "SchedulerGoogleServiceAccountJson")
                .ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);

            var folderId = settings.GetValueOrDefault("SchedulerGoogleDriveFolderId") ?? settings.GetValueOrDefault("GoogleDriveFolderId");
            var json = settings.GetValueOrDefault("SchedulerGoogleServiceAccountJson") ?? settings.GetValueOrDefault("GoogleServiceAccountJson");

            if (!string.IsNullOrWhiteSpace(folderId) && !string.IsNullOrWhiteSpace(json))
            {
                try
                {
                    return await googleCloudService.DownloadImageToTempCacheAsync(json, folderId, mediaItem.Filename, cancellationToken);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Failed downloading Google Drive media '{Filename}'", mediaItem.Filename);
                }
            }
        }

        if (File.Exists(mediaItem.FilePath))
        {
            return mediaItem.FilePath;
        }

        return null;
    }

    private static PostResponse MapToResponse(Post post)
    {
        return new PostResponse
        {
            Id = post.Id,
            Caption = post.Caption,
            Status = post.Status,
            ScheduledAt = post.ScheduledAt,
            PublishedAt = post.PublishedAt,
            CreatedAt = post.CreatedAt,
            UpdatedAt = post.UpdatedAt,
            MediaItems = post.PostMedia
                .OrderBy(pm => pm.DisplayOrder)
                .Where(pm => pm.MediaItem != null)
                .Select(pm => new PostMediaItemResponse
                {
                    MediaItemId = pm.MediaItemId,
                    Filename = pm.MediaItem.Filename,
                    MimeType = pm.MediaItem.MimeType,
                    Dimensions = pm.MediaItem.Dimensions,
                    FileSizeFormatted = MediaLibraryService.FormatFileSize(pm.MediaItem.FileSizeBytes),
                    PreviewUrl = $"api/media/{pm.MediaItemId}/preview",
                    DisplayOrder = pm.DisplayOrder
                }).ToList(),
            Targets = post.Targets
                .Where(t => t.SocialAccount != null)
                .Select(t => new PostTargetResponse
                {
                    TargetId = t.Id,
                    SocialAccountId = t.SocialAccountId,
                    Platform = t.SocialAccount.Platform,
                    AccountName = t.SocialAccount.AccountName,
                    Username = t.SocialAccount.Username,
                    Status = t.Status,
                    ExternalPostId = t.ExternalPostId,
                    ErrorMessage = t.ErrorMessage,
                    PublishedAt = t.PublishedAt
                }).ToList()
        };
    }
}
