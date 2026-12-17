using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Postviora.Api.Common.Exceptions;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Drive.v3;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;

namespace Postviora.Api.Features.Scheduler;

public class GoogleCloudService(ILogger<GoogleCloudService> logger)
{
    private static readonly string[] Scopes = [
        SheetsService.Scope.Spreadsheets,
        DriveService.Scope.DriveReadonly
    ];

    public string ExtractSpreadsheetId(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        var trimmed = input.Trim();

        // Match URL pattern: https://docs.google.com/spreadsheets/d/{SPREADSHEET_ID}/...
        var match = Regex.Match(trimmed, @"/spreadsheets/d/([a-zA-Z0-9-_]+)", RegexOptions.IgnoreCase);
        if (match.Success && match.Groups.Count > 1)
        {
            return match.Groups[1].Value;
        }

        return trimmed;
    }

    public string ExtractDriveFolderId(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        var trimmed = input.Trim();

        // Match URL pattern: https://drive.google.com/drive/folders/{FOLDER_ID} or /folders/{FOLDER_ID}
        var match = Regex.Match(trimmed, @"/folders/([a-zA-Z0-9-_]+)", RegexOptions.IgnoreCase);
        if (match.Success && match.Groups.Count > 1)
        {
            return match.Groups[1].Value;
        }

        return trimmed;
    }

    public (GoogleCredential Credential, string ClientEmail) CreateCredentialFromJson(string jsonContent)
    {
        if (string.IsNullOrWhiteSpace(jsonContent))
        {
            throw new ValidationException("Google Service Account JSON key is required.");
        }

        try
        {
            using var doc = JsonDocument.Parse(jsonContent);
            var root = doc.RootElement;
            var clientEmail = root.TryGetProperty("client_email", out var emailProp) ? emailProp.GetString() : null;

            if (string.IsNullOrWhiteSpace(clientEmail))
            {
                throw new ValidationException("Invalid Service Account JSON: 'client_email' property was not found.");
            }

#pragma warning disable CS0618
            var credential = GoogleCredential.FromJson(jsonContent).CreateScoped(Scopes);
#pragma warning restore CS0618
            return (credential, clientEmail);
        }
        catch (JsonException ex)
        {
            throw new ValidationException($"Invalid Google Service Account JSON format: {ex.Message}");
        }
    }

    public async Task<TestGoogleConnectionResponse> TestConnectionAsync(
        string? jsonContent,
        string? spreadsheetInput,
        string? sheetName,
        string? driveFolderInput,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(jsonContent))
        {
            return new TestGoogleConnectionResponse
            {
                Success = false,
                Message = "Please provide your Google Service Account JSON credentials."
            };
        }

        var spreadsheetId = ExtractSpreadsheetId(spreadsheetInput);
        if (string.IsNullOrWhiteSpace(spreadsheetId))
        {
            return new TestGoogleConnectionResponse
            {
                Success = false,
                Message = "Please provide a valid Google Spreadsheet ID or URL."
            };
        }

        var folderId = ExtractDriveFolderId(driveFolderInput);
        if (string.IsNullOrWhiteSpace(folderId))
        {
            return new TestGoogleConnectionResponse
            {
                Success = false,
                Message = "Please provide a valid Google Drive Folder ID or URL."
            };
        }

        try
        {
            var (credential, clientEmail) = CreateCredentialFromJson(jsonContent);

            var sheetsService = new SheetsService(new BaseClientService.Initializer
            {
                HttpClientInitializer = credential,
                ApplicationName = "Postviora"
            });

            var driveService = new DriveService(new BaseClientService.Initializer
            {
                HttpClientInitializer = credential,
                ApplicationName = "Postviora"
            });

            // 1. Test Google Sheets
            var sheetMetaReq = sheetsService.Spreadsheets.Get(spreadsheetId);
            var sheetMeta = await sheetMetaReq.ExecuteAsync(cancellationToken);
            var sheetTitle = sheetMeta.Properties.Title;

            var effectiveTab = string.IsNullOrWhiteSpace(sheetName)
                ? (sheetMeta.Sheets.FirstOrDefault()?.Properties.Title ?? "Sheet1")
                : sheetName.Trim();

            var range = $"{effectiveTab}!A:F";
            var valuesReq = sheetsService.Spreadsheets.Values.Get(spreadsheetId, range);
            var valuesRes = await valuesReq.ExecuteAsync(cancellationToken);
            var rowCount = valuesRes.Values != null ? Math.Max(0, valuesRes.Values.Count - 1) : 0;

            // 2. Test Google Drive
            var folderReq = driveService.Files.Get(folderId);
            folderReq.Fields = "id, name, mimeType";
            var folder = await folderReq.ExecuteAsync(cancellationToken);

            var listReq = driveService.Files.List();
            listReq.Q = $"'{folderId}' in parents and trashed = false and mimeType contains 'image/'";
            listReq.Fields = "files(id, name)";
            listReq.PageSize = 100;
            var driveFiles = await listReq.ExecuteAsync(cancellationToken);
            var imageCount = driveFiles.Files?.Count ?? 0;

            return new TestGoogleConnectionResponse
            {
                Success = true,
                Message = $"Connected successfully to Google Sheet '{sheetTitle}' and Drive Folder '{folder.Name}'!",
                ServiceAccountEmail = clientEmail,
                SheetTitle = sheetTitle,
                RowsCount = rowCount,
                DriveFolderName = folder.Name,
                DriveImagesCount = imageCount
            };
        }
        catch (Google.GoogleApiException gex)
        {
            logger.LogError(gex, "Google API error during connection test");
            return new TestGoogleConnectionResponse
            {
                Success = false,
                Message = $"Google API Error ({gex.HttpStatusCode}): {gex.Message}. Make sure you shared the Sheet and Drive folder with your Service Account email as Editor/Viewer!"
            };
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected error during Google connection test");
            return new TestGoogleConnectionResponse
            {
                Success = false,
                Message = $"Connection failed: {ex.Message}"
            };
        }
    }

    public async Task<List<GoogleQueueRow>> ReadSheetRowsAsync(
        string jsonContent,
        string spreadsheetInput,
        string? sheetName,
        CancellationToken cancellationToken = default)
    {
        var spreadsheetId = ExtractSpreadsheetId(spreadsheetInput);
        var (credential, _) = CreateCredentialFromJson(jsonContent);

        var sheetsService = new SheetsService(new BaseClientService.Initializer
        {
            HttpClientInitializer = credential,
            ApplicationName = "Postviora"
        });

        var effectiveTab = string.IsNullOrWhiteSpace(sheetName) ? "Sheet1" : sheetName.Trim();

        var range = $"'{effectiveTab.Replace("'", "''")}'!A:Z";
        var request = sheetsService.Spreadsheets.Values.Get(spreadsheetId, range);
        var response = await request.ExecuteAsync(cancellationToken);

        if (response.Values == null || response.Values.Count == 0)
        {
            return [];
        }

        var headerRow = response.Values[0].Select(c => c?.ToString()?.Trim() ?? string.Empty).ToList();

        // Detect column positions dynamically
        var imgIdx = FindColumnIndex(headerRow, ["image", "imagename", "image_name", "file", "photo", "link", "url"], 0);
        var captionIdx = FindColumnIndex(headerRow, ["caption", "content", "text", "message", "post"], 1);
        var tagsIdx = FindColumnIndex(headerRow, ["tags", "tag", "hashtags", "hashtag"], 2);
        var platformsIdx = FindColumnIndex(headerRow, ["platforms", "platform", "channel", "channels"], 3);
        var scheduleIdx = FindColumnIndex(headerRow, ["scheduletime", "schedule", "scheduled_at", "time", "date"], 4);
        var statusIdx = FindColumnIndex(headerRow, ["status", "state"], 5);

        var results = new List<GoogleQueueRow>();

        for (var i = 1; i < response.Values.Count; i++)
        {
            var row = response.Values[i];
            if (row.Count == 0) continue;

            var imageName = GetValue(row, imgIdx);
            if (string.IsNullOrWhiteSpace(imageName)) continue;

            results.Add(new GoogleQueueRow
            {
                SheetRowNumber = i + 1, // 1-indexed for Google Sheets API (e.g. row 2, 3...)
                RowIndex = i - 1,       // 0-indexed data index
                ImageName = imageName,
                Caption = GetValue(row, captionIdx),
                Tags = GetValue(row, tagsIdx),
                Platforms = GetValue(row, platformsIdx),
                ScheduleTime = GetValue(row, scheduleIdx),
                Status = GetValue(row, statusIdx) ?? "Pending",
                StatusColumnIndex = statusIdx
            });
        }

        return results;
    }

    public async Task<List<GoogleDriveImageInfo>> ListDriveImagesAsync(
        string jsonContent,
        string driveFolderInput,
        CancellationToken cancellationToken = default)
    {
        var folderId = ExtractDriveFolderId(driveFolderInput);
        var (credential, _) = CreateCredentialFromJson(jsonContent);

        var driveService = new DriveService(new BaseClientService.Initializer
        {
            HttpClientInitializer = credential,
            ApplicationName = "Postviora"
        });

        var request = driveService.Files.List();
        request.Q = $"'{folderId}' in parents and trashed = false and mimeType contains 'image/'";
        request.Fields = "nextPageToken,files(id, name, mimeType, size)";
        request.PageSize = 250;

        var files = new List<GoogleDriveImageInfo>();
        do
        {
            var response = await request.ExecuteAsync(cancellationToken);
            if (response.Files is not null)
            {
                files.AddRange(response.Files.Select(f => new GoogleDriveImageInfo
                {
                    FileId = f.Id,
                    FileName = f.Name,
                    MimeType = f.MimeType,
                    FileSizeBytes = f.Size ?? 0
                }));
            }
            request.PageToken = response.NextPageToken;
        } while (!string.IsNullOrEmpty(request.PageToken));

        return files;
    }

    public async Task<string> DownloadImageToTempCacheAsync(
        string jsonContent,
        string driveFolderInput,
        string imageNameOrId,
        CancellationToken cancellationToken = default)
    {
        var (credential, _) = CreateCredentialFromJson(jsonContent);
        var driveService = new DriveService(new BaseClientService.Initializer
        {
            HttpClientInitializer = credential,
            ApplicationName = "Postviora"
        });

        string fileId;
        string fileName;

        // Check if imageNameOrId is a Google Drive URL
        var match = Regex.Match(imageNameOrId, @"/d/([a-zA-Z0-9-_]+)", RegexOptions.IgnoreCase);
        if (match.Success && match.Groups.Count > 1)
        {
            fileId = match.Groups[1].Value;
            var fileMeta = await driveService.Files.Get(fileId).ExecuteAsync(cancellationToken);
            fileName = fileMeta.Name ?? $"{fileId}.jpg";
        }
        else
        {
            // Search by filename in folder
            var folderId = ExtractDriveFolderId(driveFolderInput);
            var query = $"'{folderId}' in parents and name = '{imageNameOrId}' and trashed = false";
            var listReq = driveService.Files.List();
            listReq.Q = query;
            listReq.Fields = "files(id, name, mimeType)";
            var listRes = await listReq.ExecuteAsync(cancellationToken);

            var file = listRes.Files?.FirstOrDefault();
            if (file == null)
            {
                throw new NotFoundException($"Image '{imageNameOrId}' was not found in Google Drive folder '{folderId}'.");
            }

            fileId = file.Id;
            fileName = file.Name;
        }

        var tempDir = Path.Combine(Path.GetTempPath(), "PostvioraGoogleDriveCache");
        if (!Directory.Exists(tempDir))
        {
            Directory.CreateDirectory(tempDir);
        }

        var sanitizedFileName = Path.GetFileName(fileName);
        var localFilePath = Path.Combine(tempDir, $"{fileId}_{sanitizedFileName}");

        if (File.Exists(localFilePath) && new FileInfo(localFilePath).Length > 0)
        {
            return localFilePath;
        }

        var getReq = driveService.Files.Get(fileId);
        using (var fileStream = new FileStream(localFilePath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            await getReq.DownloadAsync(fileStream, cancellationToken);
        }

        return localFilePath;
    }

    public async Task UpdateSheetRowStatusAsync(
        string jsonContent,
        string spreadsheetInput,
        string? sheetName,
        int sheetRowNumber,
        int statusColumnIndex,
        string newStatus,
        CancellationToken cancellationToken = default)
    {
        var spreadsheetId = ExtractSpreadsheetId(spreadsheetInput);
        var (credential, _) = CreateCredentialFromJson(jsonContent);

        var sheetsService = new SheetsService(new BaseClientService.Initializer
        {
            HttpClientInitializer = credential,
            ApplicationName = "Postviora"
        });

        var effectiveTab = string.IsNullOrWhiteSpace(sheetName) ? "Sheet1" : sheetName.Trim();
        var colLetter = GetColumnLetter(statusColumnIndex);
        var range = $"'{effectiveTab.Replace("'", "''")}'!{colLetter}{sheetRowNumber}";

        var valueRange = new ValueRange
        {
            Values = [new List<object> { newStatus }]
        };

        var updateReq = sheetsService.Spreadsheets.Values.Update(valueRange, spreadsheetId, range);
        updateReq.ValueInputOption = SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.USERENTERED;
        await updateReq.ExecuteAsync(cancellationToken);
    }

    private static int FindColumnIndex(List<string> headers, string[] matchCandidates, int defaultIndex)
    {
        for (var i = 0; i < headers.Count; i++)
        {
            var h = headers[i].Replace(" ", "").Replace("_", "").ToLowerInvariant();
            foreach (var cand in matchCandidates)
            {
                if (h.Equals(cand.Replace("_", ""), StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }
        }
        return defaultIndex;
    }

    private static string? GetValue(IList<object> row, int index)
    {
        if (index < 0 || index >= row.Count) return null;
        var val = row[index]?.ToString()?.Trim();
        return string.IsNullOrWhiteSpace(val) ? null : val;
    }

    private static string GetColumnLetter(int colIndex)
    {
        // 0 -> A, 1 -> B, ... 25 -> Z
        var col = colIndex + 1;
        var result = string.Empty;
        while (col > 0)
        {
            var rem = (col - 1) % 26;
            result = (char)('A' + rem) + result;
            col = (col - rem) / 26;
        }
        return result;
    }
}

public sealed class GoogleQueueRow
{
    public int SheetRowNumber { get; init; }
    public int RowIndex { get; init; }
    public string ImageName { get; init; } = string.Empty;
    public string? Caption { get; init; }
    public string? Tags { get; init; }
    public string? Platforms { get; init; }
    public string? ScheduleTime { get; init; }
    public string Status { get; init; } = "Pending";
    public int StatusColumnIndex { get; init; } = 5;
}

public sealed class GoogleDriveImageInfo
{
    public string FileId { get; init; } = string.Empty;
    public string FileName { get; init; } = string.Empty;
    public string MimeType { get; init; } = string.Empty;
    public long FileSizeBytes { get; init; }
}
