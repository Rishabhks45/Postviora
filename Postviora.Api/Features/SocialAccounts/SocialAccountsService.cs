using System.Text.Json;
using Postviora.Api.Common.Entities;
using Postviora.Api.Common.Exceptions;
using Postviora.Api.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Postviora.Api.Features.SocialAccounts;

public class SocialAccountsService(
    PostvioraDbContext dbContext,
    IHttpClientFactory httpClientFactory,
    ILogger<SocialAccountsService> logger)
{
    public async Task<List<SocialAccountResponse>> GetAllSocialAccountsAsync(GetAllSocialAccountsRequest request, CancellationToken cancellationToken = default)
    {
        var query = dbContext.SocialAccounts
            .AsNoTracking()
            .Where(sa => !sa.IsDeleted);

        if (!string.IsNullOrWhiteSpace(request.Platform))
        {
            var p = request.Platform.Trim().ToLowerInvariant();
            query = query.Where(sa => sa.Platform.ToLower() == p);
        }

        if (request.IsActive.HasValue)
        {
            query = query.Where(sa => sa.IsActive == request.IsActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var s = $"%{request.Search.Trim()}%";
            query = query.Where(sa => EF.Functions.ILike(sa.AccountName, s) ||
                                      (sa.Username != null && EF.Functions.ILike(sa.Username, s)) ||
                                      EF.Functions.ILike(sa.PlatformAccountId, s));
        }

        var accounts = await query
            .OrderBy(sa => sa.Platform)
            .ThenBy(sa => sa.AccountName)
            .ToListAsync(cancellationToken);

        return accounts.Select(MapToResponse).ToList();
    }

    public async Task<SocialAccountResponse> GetSocialAccountByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var account = await dbContext.SocialAccounts
            .AsNoTracking()
            .FirstOrDefaultAsync(sa => sa.Id == id && !sa.IsDeleted, cancellationToken)
            ?? throw new NotFoundException($"Social account with ID '{id}' was not found.");

        return MapToResponse(account);
    }

    public async Task<SocialAccountResponse> CreateSocialAccountAsync(CreateSocialAccountRequest request, CancellationToken cancellationToken = default)
    {
        var trimmedToken = request.AccessToken.Trim();
        var platform = request.Platform.Trim().ToLowerInvariant();
        var pageId = request.PlatformAccountId.Trim();
        var accountName = request.AccountName.Trim();
        var username = string.IsNullOrWhiteSpace(request.Username) ? accountName : request.Username.Trim();

        // If Facebook, resolve permanent page token if possible
        if (platform == "facebook" && !string.IsNullOrWhiteSpace(pageId))
        {
            var appCredentials = await GetAppCredentialsAsync(cancellationToken);
            trimmedToken = await ResolvePermanentFacebookPageTokenAsync(trimmedToken, pageId, appCredentials.AppId, appCredentials.AppSecret, cancellationToken);
        }

        // Check if account with same platform and platformAccountId already exists
        var existing = await dbContext.SocialAccounts
            .FirstOrDefaultAsync(sa => sa.Platform == platform && sa.PlatformAccountId == pageId, cancellationToken);

        if (existing != null)
        {
            existing.AccountName = accountName;
            existing.Username = username;
            existing.AccessToken = trimmedToken;
            existing.IsActive = true;
            existing.IsDeleted = false;
            existing.UpdatedAt = DateTimeOffset.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);
            return MapToResponse(existing);
        }

        var newAccount = new SocialAccount
        {
            Id = Guid.NewGuid(),
            Platform = platform,
            PlatformAccountId = pageId,
            AccountName = accountName,
            Username = username,
            AccessToken = trimmedToken,
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };

        dbContext.SocialAccounts.Add(newAccount);
        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Added new social account '{AccountName}' ({Platform}) with ID {Id}.", accountName, platform, newAccount.Id);
        return MapToResponse(newAccount);
    }

    public async Task<SocialAccountResponse> UpdateSocialAccountAsync(Guid id, UpdateSocialAccountRequest request, CancellationToken cancellationToken = default)
    {
        var account = await dbContext.SocialAccounts
            .FirstOrDefaultAsync(sa => sa.Id == id && !sa.IsDeleted, cancellationToken)
            ?? throw new NotFoundException($"Social account with ID '{id}' was not found.");

        account.AccountName = request.AccountName.Trim();
        account.Username = string.IsNullOrWhiteSpace(request.Username) ? request.AccountName.Trim() : request.Username.Trim();
        account.PlatformAccountId = request.PlatformAccountId.Trim();
        account.IsActive = request.IsActive;
        account.UpdatedAt = DateTimeOffset.UtcNow;

        if (!string.IsNullOrWhiteSpace(request.AccessToken))
        {
            var token = request.AccessToken.Trim();
            if (account.Platform == "facebook")
            {
                var creds = await GetAppCredentialsAsync(cancellationToken);
                token = await ResolvePermanentFacebookPageTokenAsync(token, account.PlatformAccountId, creds.AppId, creds.AppSecret, cancellationToken);
            }
            account.AccessToken = token;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return MapToResponse(account);
    }

    public async Task<bool> DeleteSocialAccountAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var account = await dbContext.SocialAccounts
            .FirstOrDefaultAsync(sa => sa.Id == id && !sa.IsDeleted, cancellationToken)
            ?? throw new NotFoundException($"Social account with ID '{id}' was not found.");

        account.IsDeleted = true;
        account.IsActive = false;
        account.UpdatedAt = DateTimeOffset.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Soft-deleted social account '{AccountName}' ({Id}).", account.AccountName, id);
        return true;
    }

    public async Task<SocialAccountResponse> ToggleSocialAccountStatusAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var account = await dbContext.SocialAccounts
            .FirstOrDefaultAsync(sa => sa.Id == id && !sa.IsDeleted, cancellationToken)
            ?? throw new NotFoundException($"Social account with ID '{id}' was not found.");

        account.IsActive = !account.IsActive;
        account.UpdatedAt = DateTimeOffset.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);
        return MapToResponse(account);
    }

    public async Task<TestSocialAccountConnectionResponse> TestConnectionAsync(TestSocialAccountConnectionRequest request, CancellationToken cancellationToken = default)
    {
        var platform = request.Platform.Trim().ToLowerInvariant();
        var token = request.AccessToken.Trim();
        var client = httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(15);

        if (platform == "instagram")
        {
            try
            {
                var igUrl = $"https://graph.instagram.com/me?fields=id,username,account_type&access_token={Uri.EscapeDataString(token)}";
                var igRes = await client.GetAsync(igUrl, cancellationToken);
                var igBody = await igRes.Content.ReadAsStringAsync(cancellationToken);

                if (igRes.IsSuccessStatusCode)
                {
                    using var doc = JsonDocument.Parse(igBody);
                    var id = doc.RootElement.TryGetProperty("id", out var ip) ? ip.GetString() : null;
                    var username = doc.RootElement.TryGetProperty("username", out var up) ? up.GetString() : null;

                    return new TestSocialAccountConnectionResponse
                    {
                        IsValid = true,
                        ResolvedPageId = id,
                        ResolvedPageName = username,
                        Message = $"Instagram verified! Connected as @{username} (ID: {id})."
                    };
                }

                return new TestSocialAccountConnectionResponse
                {
                    IsValid = false,
                    Message = $"Instagram API Error: {igBody}"
                };
            }
            catch (Exception ex)
            {
                return new TestSocialAccountConnectionResponse { IsValid = false, Message = $"Connection error: {ex.Message}" };
            }
        }

        // Facebook testing
        try
        {
            var creds = await GetAppCredentialsAsync(cancellationToken);
            var permanentToken = token;
            var targetPageId = request.PlatformAccountId?.Trim();

            // First query /me
            var meUrl = $"https://graph.facebook.com/v21.0/me?fields=id,name&access_token={Uri.EscapeDataString(token)}";
            var meRes = await client.GetAsync(meUrl, cancellationToken);
            var meBody = await meRes.Content.ReadAsStringAsync(cancellationToken);

            if (!meRes.IsSuccessStatusCode)
            {
                return new TestSocialAccountConnectionResponse
                {
                    IsValid = false,
                    Message = $"Facebook API rejected token: {meBody}"
                };
            }

            using var meDoc = JsonDocument.Parse(meBody);
            var userId = meDoc.RootElement.TryGetProperty("id", out var ui) ? ui.GetString() : null;
            var userName = meDoc.RootElement.TryGetProperty("name", out var un) ? un.GetString() : null;

            // If targetPageId provided, resolve permanent page token
            if (!string.IsNullOrWhiteSpace(targetPageId))
            {
                permanentToken = await ResolvePermanentFacebookPageTokenAsync(token, targetPageId, creds.AppId, creds.AppSecret, cancellationToken);

                // Verify page token
                var checkUrl = $"https://graph.facebook.com/v21.0/{targetPageId}?fields=id,name&access_token={Uri.EscapeDataString(permanentToken)}";
                var checkRes = await client.GetAsync(checkUrl, cancellationToken);
                if (checkRes.IsSuccessStatusCode)
                {
                    var checkJson = await checkRes.Content.ReadAsStringAsync(cancellationToken);
                    using var cDoc = JsonDocument.Parse(checkJson);
                    var pName = cDoc.RootElement.TryGetProperty("name", out var pn) ? pn.GetString() : userName;

                    return new TestSocialAccountConnectionResponse
                    {
                        IsValid = true,
                        ResolvedPageId = targetPageId,
                        ResolvedPageName = pName,
                        PermanentAccessToken = permanentToken,
                        IsPermanentToken = true,
                        Message = $"Facebook Page '{pName}' (ID: {targetPageId}) connection verified! Permanent Page token generated."
                    };
                }
            }

            return new TestSocialAccountConnectionResponse
            {
                IsValid = true,
                ResolvedPageId = userId,
                ResolvedPageName = userName,
                PermanentAccessToken = token,
                IsPermanentToken = false,
                Message = $"Authenticated as Facebook User: '{userName}' (ID: {userId})."
            };
        }
        catch (Exception ex)
        {
            return new TestSocialAccountConnectionResponse
            {
                IsValid = false,
                Message = $"Connection failed: {ex.Message}"
            };
        }
    }

    private async Task<(string AppId, string AppSecret)> GetAppCredentialsAsync(CancellationToken cancellationToken)
    {
        var settings = await dbContext.AppSettings
            .AsNoTracking()
            .Where(s => s.Key == "MetaAppId" || s.Key == "MetaAppSecret")
            .ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);

        var appId = settings.GetValueOrDefault("MetaAppId", "1935985684040976");
        var appSecret = settings.GetValueOrDefault("MetaAppSecret", "23b75b0baedb772c83a9c6a36b5a05ed");
        return (appId, appSecret);
    }

    private async Task<string> ResolvePermanentFacebookPageTokenAsync(string token, string pageId, string? appId, string? appSecret, CancellationToken cancellationToken)
    {
        try
        {
            var client = httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(15);
            var activeToken = token;

            var effectiveAppId = !string.IsNullOrWhiteSpace(appId) ? appId.Trim() : "1935985684040976";
            var effectiveSecret = !string.IsNullOrWhiteSpace(appSecret) ? appSecret.Trim() : "23b75b0baedb772c83a9c6a36b5a05ed";

            // 1. Long-Lived Token Exchange
            var exchangeUrl = $"https://graph.facebook.com/v21.0/oauth/access_token?grant_type=fb_exchange_token&client_id={effectiveAppId}&client_secret={effectiveSecret}&fb_exchange_token={Uri.EscapeDataString(token)}";
            var exchangeRes = await client.GetAsync(exchangeUrl, cancellationToken);
            if (exchangeRes.IsSuccessStatusCode)
            {
                var exJson = await exchangeRes.Content.ReadAsStringAsync(cancellationToken);
                using var exDoc = JsonDocument.Parse(exJson);
                if (exDoc.RootElement.TryGetProperty("access_token", out var llProp))
                {
                    var llToken = llProp.GetString();
                    if (!string.IsNullOrWhiteSpace(llToken)) activeToken = llToken;
                }
            }

            // 2. Page Token Fetch
            var pageUrl = $"https://graph.facebook.com/v21.0/{pageId}?fields=access_token&access_token={Uri.EscapeDataString(activeToken)}";
            var pageRes = await client.GetAsync(pageUrl, cancellationToken);
            if (pageRes.IsSuccessStatusCode)
            {
                var pageJson = await pageRes.Content.ReadAsStringAsync(cancellationToken);
                using var pDoc = JsonDocument.Parse(pageJson);
                if (pDoc.RootElement.TryGetProperty("access_token", out var patProp))
                {
                    var pageToken = patProp.GetString();
                    if (!string.IsNullOrWhiteSpace(pageToken)) return pageToken;
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not automatically resolve permanent page token for {PageId}.", pageId);
        }

        return token;
    }

    private static SocialAccountResponse MapToResponse(SocialAccount sa)
    {
        var preview = sa.AccessToken.Length > 16
            ? $"{sa.AccessToken[..8]}...{sa.AccessToken[^6..]}"
            : "••••••••";

        return new SocialAccountResponse
        {
            Id = sa.Id,
            Platform = sa.Platform,
            PlatformAccountId = sa.PlatformAccountId,
            AccountName = sa.AccountName,
            Username = sa.Username,
            AccessTokenPreview = preview,
            IsActive = sa.IsActive,
            MetadataJson = sa.MetadataJson,
            CreatedAt = sa.CreatedAt,
            UpdatedAt = sa.UpdatedAt
        };
    }
}
