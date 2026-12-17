namespace Postviora.Api.Common.Entities;

public class SocialAccount : BaseAuditableEntity
{
    public string Platform { get; set; } = string.Empty;
    public string PlatformAccountId { get; set; } = string.Empty;
    public string AccountName { get; set; } = string.Empty;
    public string? Username { get; set; }
    public string AccessToken { get; set; } = string.Empty;
    public DateTimeOffset? TokenExpiresAt { get; set; }
    public bool IsActive { get; set; } = true;
    public string? MetadataJson { get; set; }

    public List<PostTarget> PostTargets { get; set; } = new();
}
