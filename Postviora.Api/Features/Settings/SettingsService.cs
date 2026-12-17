using System.Text.Json;
using Postviora.Api.Common.Entities;
using Postviora.Api.Features.Scheduler;
using Postviora.Api.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Postviora.Api.Features.Settings;

public class SettingsService(
    PostvioraDbContext dbContext,
    IHttpClientFactory httpClientFactory,
    GoogleCloudService googleCloudService,
    ILogger<SettingsService> logger)
{
    private const string KeyMetaAppId = "MetaAppId";
    private const string KeyMetaAppSecret = "MetaAppSecret";
    private const string KeyMetaAccessToken = "MetaAccessToken";
    private const string KeyFacebookAccessToken = "FacebookAccessToken";
    private const string KeyFacebookPageId = "FacebookPageId";
    private const string KeyFacebookPageName = "FacebookPageName";
    private const string KeyInstagramAccessToken = "InstagramAccessToken";
    private const string KeyInstagramUsername = "InstagramUsername";
    private const string KeyMetaApiVersion = "MetaApiVersion";

    // Google Cloud Settings Keys
    private const string KeyGoogleSpreadsheetId = "SchedulerGoogleSpreadsheetId";
    private const string KeyGoogleSheetName = "SchedulerGoogleSheetName";
    private const string KeyGoogleDriveFolderId = "SchedulerGoogleDriveFolderId";
    private const string KeyGoogleServiceAccountJson = "SchedulerGoogleServiceAccountJson";
    private const string KeySchedulerInterval = "SchedulerIntervalMinutes";
    private const string KeySchedulerEnabled = "SchedulerEnabled";

    public async Task<AppSettingsResponse> GetAllSettingsAsync(CancellationToken cancellationToken = default)
    {
        var settings = await dbContext.AppSettings
            .AsNoTracking()
            .ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);

        var metaAppId = settings.GetValueOrDefault(KeyMetaAppId, string.Empty);
        var metaAppSecret = settings.GetValueOrDefault(KeyMetaAppSecret, string.Empty);
        var metaAccessToken = settings.GetValueOrDefault(KeyMetaAccessToken, string.Empty);
        var fbAccessToken = settings.GetValueOrDefault(KeyFacebookAccessToken, string.Empty);
        var fbPageId = settings.GetValueOrDefault(KeyFacebookPageId, string.Empty);
        var fbPageName = settings.GetValueOrDefault(KeyFacebookPageName, string.Empty);
        var igAccessToken = settings.GetValueOrDefault(KeyInstagramAccessToken, string.Empty);
        var igUsername = settings.GetValueOrDefault(KeyInstagramUsername, string.Empty);
        var metaApiVersion = settings.GetValueOrDefault(KeyMetaApiVersion, "v21.0");

        var googleSheetId = settings.GetValueOrDefault(KeyGoogleSpreadsheetId, string.Empty);
        var googleSheetName = settings.GetValueOrDefault(KeyGoogleSheetName, "Sheet1");
        var googleDriveFolderId = settings.GetValueOrDefault(KeyGoogleDriveFolderId, string.Empty);
        var googleSaJson = settings.GetValueOrDefault(KeyGoogleServiceAccountJson, string.Empty);

        var intervalStr = settings.GetValueOrDefault(KeySchedulerInterval, "30");
        int.TryParse(intervalStr, out var interval);
        if (interval <= 0) interval = 30;

        var schedulerEnabledStr = settings.GetValueOrDefault(KeySchedulerEnabled, "false");
        var schedulerEnabled = schedulerEnabledStr.Equals("true", StringComparison.OrdinalIgnoreCase);

        // Fallbacks from social_accounts table
        var fbAccount = await dbContext.SocialAccounts.AsNoTracking().FirstOrDefaultAsync(sa => sa.Platform == "facebook", cancellationToken);
        if (fbAccount != null)
        {
            if (string.IsNullOrWhiteSpace(fbPageId)) fbPageId = fbAccount.PlatformAccountId;
            if (string.IsNullOrWhiteSpace(fbPageName)) fbPageName = fbAccount.AccountName;
            if (string.IsNullOrWhiteSpace(fbAccessToken) && !string.IsNullOrWhiteSpace(fbAccount.AccessToken) && !fbAccount.AccessToken.StartsWith("IGAA", StringComparison.OrdinalIgnoreCase))
            {
                fbAccessToken = fbAccount.AccessToken;
            }
        }

        var igAccount = await dbContext.SocialAccounts.AsNoTracking().FirstOrDefaultAsync(sa => sa.Platform == "instagram", cancellationToken);
        if (igAccount != null)
        {
            if (string.IsNullOrWhiteSpace(igUsername)) igUsername = igAccount.Username ?? igAccount.AccountName;
            if (string.IsNullOrWhiteSpace(igAccessToken)) igAccessToken = igAccount.AccessToken;
        }

        if (string.IsNullOrWhiteSpace(igAccessToken) && metaAccessToken.StartsWith("IG", StringComparison.OrdinalIgnoreCase))
        {
            igAccessToken = metaAccessToken;
        }

        var isFbConfigured = !string.IsNullOrWhiteSpace(fbAccessToken) && !string.IsNullOrWhiteSpace(fbPageId);
        var isIgConfigured = !string.IsNullOrWhiteSpace(igAccessToken);
        var isConfigured = isFbConfigured || isIgConfigured || !string.IsNullOrWhiteSpace(metaAccessToken);

        string? googleEmail = null;
        if (!string.IsNullOrWhiteSpace(googleSaJson))
        {
            try
            {
                var (_, clientEmail) = googleCloudService.CreateCredentialFromJson(googleSaJson);
                googleEmail = clientEmail;
            }
            catch
            {
                // Ignore parse errors
            }
        }

        var isGoogleConfigured = !string.IsNullOrWhiteSpace(googleSaJson) &&
                                 !string.IsNullOrWhiteSpace(googleSheetId) &&
                                 !string.IsNullOrWhiteSpace(googleDriveFolderId);

        DateTimeOffset? latestUpdate = null;
        if (await dbContext.AppSettings.AnyAsync(cancellationToken))
        {
            latestUpdate = await dbContext.AppSettings.MaxAsync(s => (DateTimeOffset?)s.UpdatedAt, cancellationToken);
        }

        return new AppSettingsResponse
        {
            MetaAppId = metaAppId,
            MetaAppSecret = metaAppSecret,
            MetaAccessToken = metaAccessToken,
            FacebookAccessToken = fbAccessToken,
            FacebookPageId = fbPageId,
            FacebookPageName = fbPageName,
            InstagramAccessToken = igAccessToken,
            InstagramUsername = igUsername,
            MetaApiVersion = metaApiVersion,
            IsMetaConfigured = isConfigured,
            IsFacebookConfigured = isFbConfigured,
            IsInstagramConfigured = isIgConfigured,
            LastUpdatedAt = latestUpdate,
            GoogleSpreadsheetId = googleSheetId,
            GoogleSheetName = googleSheetName,
            GoogleDriveFolderId = googleDriveFolderId,
            GoogleServiceAccountEmail = googleEmail,
            HasGoogleCredentials = !string.IsNullOrWhiteSpace(googleSaJson),
            IsGoogleConfigured = isGoogleConfigured,
            SchedulerIntervalMinutes = interval,
            SchedulerEnabled = schedulerEnabled
        };
    }

    public async Task<AppSettingsResponse> UpdateSettingsAsync(UpdateSettingsRequest request, CancellationToken cancellationToken = default)
    {
        await SetSettingValueAsync(KeyMetaAppId, request.MetaAppId ?? string.Empty, "Meta Developer Application ID", cancellationToken);
        await SetSettingValueAsync(KeyMetaAppSecret, request.MetaAppSecret ?? string.Empty, "Meta Developer Application Secret", cancellationToken);
        await SetSettingValueAsync(KeyMetaAccessToken, request.MetaAccessToken ?? string.Empty, "User or System User Access Token", cancellationToken);
        await SetSettingValueAsync(KeyFacebookAccessToken, request.FacebookAccessToken ?? string.Empty, "Facebook Page Access Token", cancellationToken);
        await SetSettingValueAsync(KeyFacebookPageId, request.FacebookPageId ?? string.Empty, "Facebook Page ID", cancellationToken);
        await SetSettingValueAsync(KeyFacebookPageName, request.FacebookPageName ?? string.Empty, "Facebook Page Name", cancellationToken);
        await SetSettingValueAsync(KeyInstagramAccessToken, request.InstagramAccessToken ?? string.Empty, "Instagram Access Token", cancellationToken);
        await SetSettingValueAsync(KeyInstagramUsername, request.InstagramUsername ?? string.Empty, "Instagram Username", cancellationToken);
        await SetSettingValueAsync(KeyMetaApiVersion, request.MetaApiVersion, "Meta Graph API Version", cancellationToken);

        // Google Cloud Settings
        if (request.GoogleSpreadsheetId != null)
        {
            await SetSettingValueAsync(KeyGoogleSpreadsheetId, googleCloudService.ExtractSpreadsheetId(request.GoogleSpreadsheetId), "Google Spreadsheet ID or URL", cancellationToken);
        }
        if (request.GoogleSheetName != null)
        {
            await SetSettingValueAsync(KeyGoogleSheetName, request.GoogleSheetName.Trim(), "Google Sheet Tab Name", cancellationToken);
        }
        if (request.GoogleDriveFolderId != null)
        {
            await SetSettingValueAsync(KeyGoogleDriveFolderId, googleCloudService.ExtractDriveFolderId(request.GoogleDriveFolderId), "Google Drive Folder ID or URL", cancellationToken);
        }
        if (request.GoogleServiceAccountJson != null)
        {
            await SetSettingValueAsync(KeyGoogleServiceAccountJson, request.GoogleServiceAccountJson.Trim(), "Google Cloud Service Account JSON Key", cancellationToken);
        }
        await SetSettingValueAsync(KeySchedulerInterval, request.SchedulerIntervalMinutes.ToString(), "Scheduler Auto-Post Interval in Minutes", cancellationToken);
        await SetSettingValueAsync(KeySchedulerEnabled, request.SchedulerEnabled ? "true" : "false", "Scheduler Auto-Post Enabled", cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
        return await GetAllSettingsAsync(cancellationToken);
    }

    public async Task<TestMetaTokenResponse> TestMetaTokenAsync(TestMetaTokenRequest request, CancellationToken cancellationToken = default)
    {
        var token = request.AccessToken.Trim();
        if (string.IsNullOrWhiteSpace(token))
        {
            return new TestMetaTokenResponse
            {
                IsValid = false,
                Message = "Access token is empty."
            };
        }

        var client = httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(15);

        var version = string.IsNullOrWhiteSpace(request.ApiVersion) ? "v21.0" : request.ApiVersion.Trim();
        if (!version.StartsWith('v')) version = $"v{version}";

        var isInstagramToken = token.StartsWith("IGAA", StringComparison.OrdinalIgnoreCase);

        if (isInstagramToken)
        {
            try
            {
                var url = $"https://graph.instagram.com/{version}/me?fields=id,user_id,username&access_token={token}";
                var response = await client.GetAsync(url, cancellationToken);
                var content = await response.Content.ReadAsStringAsync(cancellationToken);

                if (response.IsSuccessStatusCode)
                {
                    using var doc = JsonDocument.Parse(content);
                    var root = doc.RootElement;
                    var id = root.TryGetProperty("id", out var idProp) ? idProp.GetString() : null;
                    var username = root.TryGetProperty("username", out var uProp) ? uProp.GetString() : null;

                    return new TestMetaTokenResponse
                    {
                        IsValid = true,
                        Message = $"Instagram Token verified for @{username ?? "User"}",
                        UserId = id,
                        UserName = username,
                        Application = "Instagram Basic Display / Graph API",
                        Scopes = ["instagram_graph_user_profile", "instagram_graph_user_media"]
                    };
                }

                return new TestMetaTokenResponse
                {
                    IsValid = false,
                    Message = $"Instagram verification failed: {content}"
                };
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Exception while verifying Instagram token");
                return new TestMetaTokenResponse
                {
                    IsValid = false,
                    Message = $"Connection error: {ex.Message}"
                };
            }
        }

        try
        {
            var meUrl = $"https://graph.facebook.com/{version}/me?fields=id,name&access_token={token}";
            var meResponse = await client.GetAsync(meUrl, cancellationToken);
            var meContent = await meResponse.Content.ReadAsStringAsync(cancellationToken);

            if (meResponse.IsSuccessStatusCode)
            {
                using var meDoc = JsonDocument.Parse(meContent);
                var meRoot = meDoc.RootElement;
                var userId = meRoot.TryGetProperty("id", out var uid) ? uid.GetString() : null;
                var userName = meRoot.TryGetProperty("name", out var uname) ? uname.GetString() : null;

                return new TestMetaTokenResponse
                {
                    IsValid = true,
                    Message = $"Token verified: Connected as {userName ?? userId}",
                    UserId = userId,
                    UserName = userName,
                    Application = "Facebook / Meta Graph API",
                    Scopes = ["pages_manage_posts", "pages_read_engagement"]
                };
            }

            return new TestMetaTokenResponse
            {
                IsValid = false,
                Message = $"Meta Graph verification failed: {meContent}"
            };
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Exception while inspecting Meta token");
            return new TestMetaTokenResponse
            {
                IsValid = false,
                Message = $"Meta API connection error: {ex.Message}"
            };
        }
    }

    private async Task SetSettingValueAsync(string key, string value, string description, CancellationToken cancellationToken)
    {
        var existing = await dbContext.AppSettings.FirstOrDefaultAsync(s => s.Key == key, cancellationToken);
        if (existing != null)
        {
            existing.Value = value;
            existing.Description = description;
            existing.UpdatedAt = DateTimeOffset.UtcNow;
        }
        else
        {
            dbContext.AppSettings.Add(new AppSetting
            {
                Key = key,
                Value = value,
                Description = description,
                UpdatedAt = DateTimeOffset.UtcNow
            });
        }
    }
}
