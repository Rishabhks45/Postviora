namespace Postviora.Api.Common.Entities;

public class User : BaseAuditableEntity
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? AvatarUrl { get; set; }

    public bool IsAdmin { get; set; } = false;
    public bool Active { get; set; } = true;

    public string? PasswordHash { get; set; }
    public string? SecurityStamp { get; set; }
    public DateTimeOffset? LastLoginAt { get; set; }
    public int AccessFailedCount { get; set; } = 0;
    public DateTimeOffset? LockoutEnd { get; set; }

    public List<RefreshToken> RefreshTokens { get; set; } = new();
}
