using FluentValidation;

namespace Postviora.Client.Services.Posts;

public sealed class CreatePostRequest
{
    public string Caption { get; set; } = string.Empty;
    public List<Guid> MediaItemIds { get; set; } = [];
    public List<Guid> TargetAccountIds { get; set; } = [];
    public DateTimeOffset? ScheduledAt { get; set; }
    public string Action { get; set; } = "publish_now"; // "publish_now", "schedule", "save_draft"
}

public class CreatePostRequestValidator : AbstractValidator<CreatePostRequest>
{
    public CreatePostRequestValidator()
    {
        RuleFor(x => x)
            .Must(x => !string.IsNullOrWhiteSpace(x.Caption) || x.MediaItemIds.Count > 0)
            .WithMessage("A post must include either text content or at least one media asset.");

        RuleFor(x => x.TargetAccountIds)
            .NotEmpty()
            .When(x => x.Action != "save_draft")
            .WithMessage("Please select at least one social account to publish or schedule this post.");

        RuleFor(x => x.ScheduledAt)
            .NotNull()
            .GreaterThan(DateTimeOffset.UtcNow)
            .When(x => x.Action == "schedule")
            .WithMessage("Scheduled date and time must be set in the future.");
    }
}

public sealed class GetAllPostsRequest
{
    public string? Status { get; set; }
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string SortBy { get; set; } = "date_desc";
}

public class GetAllPostsRequestValidator : AbstractValidator<GetAllPostsRequest>
{
    public GetAllPostsRequestValidator()
    {
        RuleFor(x => x.Page)
            .GreaterThanOrEqualTo(1).WithMessage("Page number must be at least 1.");

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 100).WithMessage("Page size must be between 1 and 100.");
    }
}

public sealed class SocialAccountOptionResponse
{
    public Guid Id { get; init; }
    public string Platform { get; init; } = string.Empty;
    public string PlatformAccountId { get; init; } = string.Empty;
    public string AccountName { get; init; } = string.Empty;
    public string? Username { get; init; }
    public bool IsActive { get; init; }
}

public sealed class PostMediaItemResponse
{
    public Guid MediaItemId { get; init; }
    public string Filename { get; init; } = string.Empty;
    public string MimeType { get; init; } = string.Empty;
    public string? Dimensions { get; init; }
    public string FileSizeFormatted { get; init; } = string.Empty;
    public string PreviewUrl { get; init; } = string.Empty;
    public int DisplayOrder { get; init; }
}

public sealed class PostTargetResponse
{
    public Guid TargetId { get; init; }
    public Guid SocialAccountId { get; init; }
    public string Platform { get; init; } = string.Empty;
    public string AccountName { get; init; } = string.Empty;
    public string? Username { get; init; }
    public string Status { get; init; } = string.Empty;
    public string? ExternalPostId { get; init; }
    public string? ErrorMessage { get; init; }
    public DateTimeOffset? PublishedAt { get; init; }
}

public sealed class PostResponse
{
    public Guid Id { get; init; }
    public string Caption { get; init; } = string.Empty;
    public string Status { get; init; } = "draft";
    public DateTimeOffset? ScheduledAt { get; init; }
    public DateTimeOffset? PublishedAt { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
    public List<PostMediaItemResponse> MediaItems { get; init; } = [];
    public List<PostTargetResponse> Targets { get; init; } = [];
}
