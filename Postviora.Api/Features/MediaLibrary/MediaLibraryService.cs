using System.Diagnostics;
using Postviora.Api.Common.Entities;
using Postviora.Api.Common.Exceptions;
using Postviora.Api.Common.Responses;
using Postviora.Api.Features.Scheduler;
using Postviora.Api.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Postviora.Api.Features.MediaLibrary;

public class MediaLibraryService(
    PostvioraDbContext dbContext,
    GoogleCloudService googleCloudService,
    ILogger<MediaLibraryService> logger)
{
    private const string KeyGoogleDriveFolderId = "SchedulerGoogleDriveFolderId";
    private const string KeyGoogleServiceAccountJson = "SchedulerGoogleServiceAccountJson";

    public async Task<PagedResponse<MediaItemResponse>> GetAllMediaItemsAsync(
        GetAllMediaItemsRequest request,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.MediaItems.AsNoTracking().Where(m => !m.IsDeleted);

        // Filter out legacy local files
        query = query.Where(m => !m.FilePath.Contains("D:\\"));

        // Search filter
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var searchPattern = $"%{request.Search.Trim()}%";
            query = query.Where(m => EF.Functions.ILike(m.Filename, searchPattern) ||
                                     EF.Functions.ILike(m.FilePath, searchPattern));
        }

        // Media type filter
        if (!string.IsNullOrWhiteSpace(request.MediaType))
        {
            var type = request.MediaType.Trim().ToLowerInvariant();
            if (type == "image")
            {
                query = query.Where(m => m.MimeType.StartsWith("image/"));
            }
            else if (type == "video")
            {
                query = query.Where(m => m.MimeType.StartsWith("video/"));
            }
        }

        var totalCount = await query.CountAsync(cancellationToken);

        // Sorting
        query = request.SortBy?.ToLowerInvariant() switch
        {
            "date_asc" => query.OrderBy(m => m.DiscoveredAt),
            "name_asc" => query.OrderBy(m => m.Filename),
            "name_desc" => query.OrderByDescending(m => m.Filename),
            "size_desc" => query.OrderByDescending(m => m.FileSizeBytes),
            "size_asc" => query.OrderBy(m => m.FileSizeBytes),
            _ => query.OrderByDescending(m => m.DiscoveredAt)
        };

        var items = await query
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        var responses = items.Select(MapToResponse).ToList();
        return PagedResponse<MediaItemResponse>.Create(responses, totalCount, request.Page, request.PageSize);
    }

    public async Task<MediaItemResponse> GetMediaItemByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await dbContext.MediaItems
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == id && !m.IsDeleted, cancellationToken);

        if (item == null)
        {
            throw new NotFoundException($"Media asset with ID '{id}' was not found.");
        }

        return MapToResponse(item);
    }

    public async Task<ScanFolderResponse> ScanFolderAsync(ScanFolderRequest request, CancellationToken cancellationToken = default)
    {
        var sw = Stopwatch.StartNew();

        var settings = await dbContext.AppSettings
            .AsNoTracking()
            .Where(s => s.Key == KeyGoogleDriveFolderId || s.Key == KeyGoogleServiceAccountJson)
            .ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);

        var folderId = settings.GetValueOrDefault(KeyGoogleDriveFolderId);
        var json = settings.GetValueOrDefault(KeyGoogleServiceAccountJson);

        if (string.IsNullOrWhiteSpace(folderId) || string.IsNullOrWhiteSpace(json))
        {
            sw.Stop();
            return new ScanFolderResponse
            {
                DiscoveredCount = 0,
                NewItemsCount = 0,
                ExistingItemsCount = 0,
                ScanDurationMs = sw.ElapsedMilliseconds,
                ScannedFolderPath = "Google Drive (Not Configured)",
                Message = "Google Drive folder is not configured. Please open Settings -> Google Cloud to set up your Google Drive credentials."
            };
        }

        try
        {
            // 1. Clean up legacy local file entries
            var legacyLocalItems = await dbContext.MediaItems
                .Where(m => m.FilePath.Contains("D:\\"))
                .ToListAsync(cancellationToken);

            if (legacyLocalItems.Count > 0)
            {
                dbContext.MediaItems.RemoveRange(legacyLocalItems);
                await dbContext.SaveChangesAsync(cancellationToken);
            }

            // 2. Fetch image assets from Google Drive folder
            var driveFiles = await googleCloudService.ListDriveImagesAsync(json, folderId, cancellationToken);

            var existingItems = await dbContext.MediaItems
                .Where(m => !m.IsDeleted)
                .ToDictionaryAsync(m => m.Filename, StringComparer.OrdinalIgnoreCase, cancellationToken);

            var newCount = 0;
            var existingCount = 0;
            var now = DateTimeOffset.UtcNow;

            foreach (var file in driveFiles)
            {
                var virtualPath = $"gdrive://{file.FileId}";
                if (existingItems.TryGetValue(file.FileName, out var existing))
                {
                    existing.FileSizeBytes = file.FileSizeBytes;
                    existing.MimeType = string.IsNullOrWhiteSpace(file.MimeType) ? "image/jpeg" : file.MimeType;
                    existing.FilePath = virtualPath;
                    existing.IsReadable = true;
                    existing.LastScannedAt = now;
                    existingCount++;
                }
                else
                {
                    var newItem = new MediaItem
                    {
                        Id = Guid.NewGuid(),
                        Filename = file.FileName,
                        FilePath = virtualPath,
                        FileSizeBytes = file.FileSizeBytes,
                        MimeType = string.IsNullOrWhiteSpace(file.MimeType) ? "image/jpeg" : file.MimeType,
                        IsReadable = true,
                        IsDeleted = false,
                        DiscoveredAt = now,
                        LastScannedAt = now
                    };
                    dbContext.MediaItems.Add(newItem);
                    newCount++;
                }
            }

            await dbContext.SaveChangesAsync(cancellationToken);
            sw.Stop();

            return new ScanFolderResponse
            {
                DiscoveredCount = driveFiles.Count,
                NewItemsCount = newCount,
                ExistingItemsCount = existingCount,
                ScanDurationMs = sw.ElapsedMilliseconds,
                ScannedFolderPath = $"Google Drive: {folderId}",
                Message = $"Synced {driveFiles.Count} cloud image assets from Google Drive in {sw.ElapsedMilliseconds}ms ({newCount} new, {existingCount} refreshed)."
            };
        }
        catch (Exception ex)
        {
            sw.Stop();
            logger.LogError(ex, "Failed to sync media assets from Google Drive");
            return new ScanFolderResponse
            {
                DiscoveredCount = 0,
                NewItemsCount = 0,
                ExistingItemsCount = 0,
                ScanDurationMs = sw.ElapsedMilliseconds,
                ScannedFolderPath = $"Google Drive: {folderId}",
                Message = $"Google Drive sync error: {ex.Message}"
            };
        }
    }

    public async Task<MediaLibraryStatsResponse> GetMediaStatsAsync(CancellationToken cancellationToken = default)
    {
        var activeMedia = dbContext.MediaItems.AsNoTracking().Where(m => !m.IsDeleted && !m.FilePath.Contains("D:\\"));

        var totalItems = await activeMedia.CountAsync(cancellationToken);
        var imagesCount = await activeMedia.CountAsync(m => m.MimeType.StartsWith("image/"), cancellationToken);
        var videosCount = await activeMedia.CountAsync(m => m.MimeType.StartsWith("video/"), cancellationToken);
        var totalBytes = await activeMedia.SumAsync(m => (long?)m.FileSizeBytes, cancellationToken) ?? 0;

        var folderSetting = await dbContext.AppSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == KeyGoogleDriveFolderId, cancellationToken);

        var folderId = folderSetting?.Value;
        var folderDisplay = string.IsNullOrWhiteSpace(folderId) ? "Google Drive (Not Configured)" : $"Google Drive: {folderId}";

        return new MediaLibraryStatsResponse
        {
            TotalItems = totalItems,
            ImagesCount = imagesCount,
            VideosCount = videosCount,
            TotalSizeBytes = totalBytes,
            TotalSizeFormatted = FormatFileSize(totalBytes),
            ConfiguredFolderPath = folderDisplay
        };
    }

    public async Task<MediaFileStreamResponse> GetMediaFileStreamAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await dbContext.MediaItems
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == id && !m.IsDeleted, cancellationToken);

        if (item == null)
        {
            throw new NotFoundException($"Media asset with ID '{id}' was not found.");
        }

        // If it's a Google Drive file, download to temp cache and stream
        string localPath;
        if (item.FilePath.StartsWith("gdrive://", StringComparison.OrdinalIgnoreCase))
        {
            var settings = await dbContext.AppSettings
                .AsNoTracking()
                .Where(s => s.Key == KeyGoogleDriveFolderId || s.Key == KeyGoogleServiceAccountJson)
                .ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);

            var folderId = settings.GetValueOrDefault(KeyGoogleDriveFolderId);
            var json = settings.GetValueOrDefault(KeyGoogleServiceAccountJson);

            if (string.IsNullOrWhiteSpace(folderId) || string.IsNullOrWhiteSpace(json))
            {
                throw new NotFoundException("Google Drive credentials not configured.");
            }

            localPath = await googleCloudService.DownloadImageToTempCacheAsync(json, folderId, item.Filename, cancellationToken);
        }
        else if (File.Exists(item.FilePath))
        {
            localPath = item.FilePath;
        }
        else
        {
            throw new NotFoundException($"Media file '{item.Filename}' could not be located.");
        }

        var stream = new FileStream(localPath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);

        return new MediaFileStreamResponse
        {
            Stream = stream,
            MimeType = item.MimeType,
            Filename = item.Filename
        };
    }

    private static MediaItemResponse MapToResponse(MediaItem item)
    {
        return new MediaItemResponse
        {
            Id = item.Id,
            Filename = item.Filename,
            FilePath = item.FilePath,
            FileSizeBytes = item.FileSizeBytes,
            FileSizeFormatted = FormatFileSize(item.FileSizeBytes),
            MimeType = item.MimeType,
            Dimensions = item.Dimensions,
            ContentHash = item.ContentHash,
            IsReadable = item.IsReadable,
            DiscoveredAt = item.DiscoveredAt,
            LastScannedAt = item.LastScannedAt,
            PreviewUrl = $"api/media/{item.Id}/preview"
        };
    }

    public static string FormatFileSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        var kb = bytes / 1024.0;
        if (kb < 1024) return $"{kb:0.#} KB";
        var mb = kb / 1024.0;
        if (mb < 1024) return $"{mb:0.#} MB";
        var gb = mb / 1024.0;
        return $"{gb:0.##} GB";
    }
}
