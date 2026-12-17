using FluentValidation;

namespace Postviora.Api.Features.Scheduler;

public sealed class SchedulerStatusResponse
{
    public bool IsEnabled { get; init; }
    public int IntervalMinutes { get; init; } = 30;
    public DateTimeOffset? LastRunAt { get; init; }
    public DateTimeOffset? NextRunAt { get; init; }
    public int TotalQueueItems { get; init; }
    public int PendingItems { get; init; }
    public int PublishedItems { get; init; }
    public int DuplicateItems { get; init; }
    public string? LastExecutionMessage { get; init; }

    // Dynamic Google Cloud Configuration
    public string GoogleSpreadsheetId { get; init; } = string.Empty;
    public string GoogleSheetName { get; init; } = "Sheet1";
    public string GoogleDriveFolderId { get; init; } = string.Empty;
    public bool HasGoogleCredentials { get; init; }
    public string? GoogleServiceAccountEmail { get; init; }
    public bool IsGoogleConfigured { get; init; }
}

public sealed class SchedulerQueueItemResponse
{
    public int RowIndex { get; init; }
    public int SheetRowNumber { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public int StatusColumnIndex { get; init; }
    public string ImageName { get; init; } = string.Empty;
    public string? Caption { get; init; }
    public string? Tags { get; init; }
    public string? Platforms { get; init; }
    public string? ScheduleTime { get; init; }
    public string Status { get; init; } = "Pending"; // "Pending", "Published", "Duplicate", "MissingImage", "Failed"
    public string? StatusDetail { get; init; }
    public bool IsDuplicate { get; init; }
    public Guid? DuplicatePostId { get; init; }
    public DateTimeOffset? DuplicatePublishedAt { get; init; }
    public string? FilePath { get; init; }
    public bool FileExists { get; init; }
    public string? DriveFileId { get; init; }
    public Guid? MediaItemId { get; init; }
}

public sealed class GetAllSchedulerQueueRequest
{
    public string? StatusFilter { get; set; } // "all", "pending", "duplicate", "published", "missing"
    public string? Search { get; set; }
}

public sealed class TriggerSchedulerRunRequest
{
    public int? RowIndex { get; set; }
}

public class TriggerSchedulerRunRequestValidator : AbstractValidator<TriggerSchedulerRunRequest>
{
    public TriggerSchedulerRunRequestValidator()
    {
        RuleFor(x => x.RowIndex)
            .GreaterThanOrEqualTo(0)
            .When(x => x.RowIndex.HasValue)
            .WithMessage("Row index must be 0 or greater.");
    }
}

public sealed class TriggerSchedulerRunResponse
{
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;
    public Guid? PostId { get; init; }
    public string? ImageName { get; init; }
    public string? Caption { get; init; }
    public List<string> TargetResults { get; init; } = [];
    public bool WasDuplicateSkipped { get; init; }
}

public sealed class UpdateSchedulerSettingsRequest
{
    public bool IsEnabled { get; set; }
    public int IntervalMinutes { get; set; } = 30;
    public string? GoogleSpreadsheetId { get; set; }
    public string? GoogleSheetName { get; set; } = "Sheet1";
    public string? GoogleDriveFolderId { get; set; }
    public string? GoogleServiceAccountJson { get; set; }
}

public class UpdateSchedulerSettingsRequestValidator : AbstractValidator<UpdateSchedulerSettingsRequest>
{
    public UpdateSchedulerSettingsRequestValidator()
    {
        RuleFor(x => x.IntervalMinutes)
            .InclusiveBetween(5, 1440)
            .WithMessage("Scheduler interval must be between 5 minutes and 24 hours (1440 minutes).");

        RuleFor(x => x.GoogleSpreadsheetId)
            .NotEmpty()
            .When(x => !string.IsNullOrWhiteSpace(x.GoogleServiceAccountJson))
            .WithMessage("Google Spreadsheet ID or URL is required when Google Service Account is configured.");

        RuleFor(x => x.GoogleDriveFolderId)
            .NotEmpty()
            .When(x => !string.IsNullOrWhiteSpace(x.GoogleServiceAccountJson))
            .WithMessage("Google Drive Folder ID or URL is required when Google Service Account is configured.");
    }
}

public sealed class TestGoogleConnectionRequest
{
    public string? GoogleSpreadsheetId { get; set; }
    public string? GoogleSheetName { get; set; } = "Sheet1";
    public string? GoogleDriveFolderId { get; set; }
    public string? GoogleServiceAccountJson { get; set; }
}

public class TestGoogleConnectionRequestValidator : AbstractValidator<TestGoogleConnectionRequest>
{
    public TestGoogleConnectionRequestValidator()
    {
        RuleFor(x => x.GoogleServiceAccountJson)
            .NotEmpty()
            .WithMessage("Google Service Account JSON key is required to test connection.");

        RuleFor(x => x.GoogleSpreadsheetId)
            .NotEmpty()
            .WithMessage("Google Spreadsheet ID or URL is required.");

        RuleFor(x => x.GoogleDriveFolderId)
            .NotEmpty()
            .WithMessage("Google Drive Folder ID or URL is required.");
    }
}

public sealed class TestGoogleConnectionResponse
{
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;
    public string? ServiceAccountEmail { get; init; }
    public string? SheetTitle { get; init; }
    public int? RowsCount { get; init; }
    public string? DriveFolderName { get; init; }
    public int? DriveImagesCount { get; init; }
}
