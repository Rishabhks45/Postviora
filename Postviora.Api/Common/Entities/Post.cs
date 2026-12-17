namespace Postviora.Api.Common.Entities;

public class Post : BaseAuditableEntity
{
    public string Caption { get; set; } = string.Empty;
    public string Status { get; set; } = "draft";
    public DateTimeOffset? ScheduledAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public User? CreatedByUser { get; set; }

    public List<PostMedia> PostMedia { get; set; } = new();
    public List<PostTarget> Targets { get; set; } = new();
    public List<PostLog> Logs { get; set; } = new();
}

public class PostMedia
{
    public Guid PostId { get; set; }
    public Post Post { get; set; } = null!;
    public Guid MediaItemId { get; set; }
    public MediaItem MediaItem { get; set; } = null!;
    public int DisplayOrder { get; set; }
}

public class PostTarget
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PostId { get; set; }
    public Post Post { get; set; } = null!;
    public Guid SocialAccountId { get; set; }
    public SocialAccount SocialAccount { get; set; } = null!;
    public string Status { get; set; } = "pending";
    public string? ExternalPostId { get; set; }
    public string? ErrorMessage { get; set; }
    public int AttemptCount { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class PostLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PostId { get; set; }
    public Post Post { get; set; } = null!;
    public Guid? TargetId { get; set; }
    public PostTarget? Target { get; set; }
    public string Level { get; set; } = "info";
    public string Message { get; set; } = string.Empty;
    public string? DetailsJson { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
