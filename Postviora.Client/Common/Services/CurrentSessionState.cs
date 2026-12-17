namespace Postviora.Client.Common.Services;

public record SessionUserInfo(
    Guid Id,
    string FirstName,
    string LastName,
    string Name,
    string Email,
    string? Phone,
    string? AvatarUrl,
    bool IsAdmin
);

public class CurrentSessionState
{
    public event Action? OnChange;

    public SessionUserInfo CurrentUser { get; private set; } = new(Guid.Empty, "", "", "Guest", "", null, null, false);

    public bool IsInitialized { get; private set; }

    public void ApplyAuthenticatedUser(SessionUserInfo user)
    {
        CurrentUser = user;
        IsInitialized = true;
        NotifyStateChanged();
    }

    public void ClearSession()
    {
        CurrentUser = new(Guid.Empty, "", "", "Guest", "", null, null, false);
        IsInitialized = false;
        NotifyStateChanged();
    }

    private void NotifyStateChanged() => OnChange?.Invoke();
}
