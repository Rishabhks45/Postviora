using FluentValidation;

namespace Postviora.Client.Services.Settings;

public sealed class UpdateSettingsRequest
{
    public string? MetaAppId { get; set; }
    public string? MetaAppSecret { get; set; }
    public string? MetaAccessToken { get; set; }
    public string? FacebookAccessToken { get; set; }
    public string? FacebookPageId { get; set; }
    public string? FacebookPageName { get; set; }
    public string? InstagramAccessToken { get; set; }
    public string? InstagramUsername { get; set; }
    public string MetaApiVersion { get; set; } = "v21.0";

    // Dynamic Google Cloud & Post Queue Configuration
    public string? GoogleSpreadsheetId { get; set; }
    public string? GoogleSheetName { get; set; } = "Sheet1";
    public string? GoogleDriveFolderId { get; set; }
    public string? GoogleServiceAccountJson { get; set; }
    public int SchedulerIntervalMinutes { get; set; } = 30;
    public bool SchedulerEnabled { get; set; }
}

public class UpdateSettingsRequestValidator : AbstractValidator<UpdateSettingsRequest>
{
    public UpdateSettingsRequestValidator()
    {
        RuleFor(x => x.MetaApiVersion)
            .NotEmpty().WithMessage("Meta API version is required (e.g. v21.0).");

        RuleFor(x => x.SchedulerIntervalMinutes)
            .InclusiveBetween(5, 1440).WithMessage("Scheduler interval must be between 5 and 1440 minutes.");
    }
}

public sealed class TestMetaTokenRequest
{
    public string AccessToken { get; set; } = string.Empty;
    public string? Platform { get; set; }
    public string? PageId { get; set; }
    public string ApiVersion { get; set; } = "v21.0";
}

public class TestMetaTokenRequestValidator : AbstractValidator<TestMetaTokenRequest>
{
    public TestMetaTokenRequestValidator()
    {
        RuleFor(x => x.AccessToken)
            .NotEmpty().WithMessage("Meta Access Token is required to test connection.");
    }
}

public sealed class SettingItemResponse
{
    public string Key { get; init; } = string.Empty;
    public string Value { get; init; } = string.Empty;
    public string? Description { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
}

public sealed class AppSettingsResponse
{
    public string MetaAppId { get; init; } = string.Empty;
    public string MetaAppSecret { get; init; } = string.Empty;
    public string MetaAccessToken { get; init; } = string.Empty;
    public string FacebookAccessToken { get; init; } = string.Empty;
    public string FacebookPageId { get; init; } = string.Empty;
    public string FacebookPageName { get; init; } = string.Empty;
    public string InstagramAccessToken { get; init; } = string.Empty;
    public string InstagramUsername { get; init; } = string.Empty;
    public string MetaApiVersion { get; init; } = "v21.0";
    public bool IsMetaConfigured { get; init; }
    public bool IsFacebookConfigured { get; init; }
    public bool IsInstagramConfigured { get; init; }
    public DateTimeOffset? LastUpdatedAt { get; init; }

    // Dynamic Google Cloud & Post Queue Configuration
    public string GoogleSpreadsheetId { get; init; } = string.Empty;
    public string GoogleSheetName { get; init; } = "Sheet1";
    public string GoogleDriveFolderId { get; init; } = string.Empty;
    public string? GoogleServiceAccountEmail { get; init; }
    public bool HasGoogleCredentials { get; init; }
    public bool IsGoogleConfigured { get; init; }
    public int SchedulerIntervalMinutes { get; init; } = 30;
    public bool SchedulerEnabled { get; init; }
}

public sealed class TestMetaTokenResponse
{
    public bool IsValid { get; init; }
    public string Message { get; init; } = string.Empty;
    public string? AppId { get; init; }
    public string? Application { get; init; }
    public string? UserId { get; init; }
    public string? UserName { get; init; }
    public List<string> Scopes { get; init; } = [];
    public DateTimeOffset? ExpiresAt { get; init; }
}
