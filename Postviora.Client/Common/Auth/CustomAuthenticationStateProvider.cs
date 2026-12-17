using System.Security.Claims;
using System.Text.Json;
using Postviora.Client.Common.Services;
using Microsoft.AspNetCore.Components.Authorization;

namespace Postviora.Client.Common.Auth;

public class CustomAuthenticationStateProvider(
    ILocalStorageService localStorage,
    CurrentSessionState session) : AuthenticationStateProvider
{
    public const string AuthTokenKey = "postviora_auth_token";
    public const string RefreshTokenKey = "postviora_refresh_token";

    private static readonly AuthenticationState AnonymousState = new(new ClaimsPrincipal(new ClaimsIdentity()));
    private Task<AuthenticationState>? _authenticationState;

    public override Task<AuthenticationState> GetAuthenticationStateAsync() =>
        _authenticationState ??= ResolveAuthenticationStateAsync();

    public async Task RestoreSessionAsync()
    {
        _authenticationState = ResolveAuthenticationStateAsync();
        NotifyAuthenticationStateChanged(_authenticationState);
        await Task.CompletedTask;
    }

    public async Task MarkUserAsAuthenticatedAsync(string token, string? refreshToken)
    {
        await localStorage.SetItemAsync(AuthTokenKey, token);
        if (!string.IsNullOrWhiteSpace(refreshToken))
        {
            await localStorage.SetItemAsync(RefreshTokenKey, refreshToken);
        }

        var authState = CreateAuthenticatedState(token);
        _authenticationState = Task.FromResult(authState);
        NotifyAuthenticationStateChanged(_authenticationState);
    }

    public async Task MarkUserAsLoggedOutAsync()
    {
        await localStorage.RemoveItemAsync(AuthTokenKey);
        await localStorage.RemoveItemAsync(RefreshTokenKey);
        session.ClearSession();

        _authenticationState = Task.FromResult(AnonymousState);
        NotifyAuthenticationStateChanged(_authenticationState);
    }

    private async Task<AuthenticationState> ResolveAuthenticationStateAsync()
    {
        try
        {
            var token = await localStorage.GetItemAsync(AuthTokenKey);
            if (string.IsNullOrWhiteSpace(token) || IsExpired(token))
            {
                session.ClearSession();
                return AnonymousState;
            }

            return CreateAuthenticatedState(token);
        }
        catch
        {
            return AnonymousState;
        }
    }

    private AuthenticationState CreateAuthenticatedState(string token)
    {
        var claims = ParseClaimsFromJwt(token).ToList();
        var identity = new ClaimsIdentity(claims, "jwt");
        var user = new ClaimsPrincipal(identity);

        var sub = claims.FirstOrDefault(c => c.Type == ClaimTypes.NameIdentifier)?.Value
                  ?? claims.FirstOrDefault(c => c.Type == "sub")?.Value;
        var userId = Guid.TryParse(sub, out var id) ? id : Guid.Empty;
        var email = claims.FirstOrDefault(c => c.Type == ClaimTypes.Email)?.Value
                    ?? claims.FirstOrDefault(c => c.Type == "email")?.Value ?? "";
        var name = claims.FirstOrDefault(c => c.Type == ClaimTypes.Name)?.Value
                   ?? claims.FirstOrDefault(c => c.Type == "name")?.Value ?? email;
        var isAdmin = claims.Any(c => c.Type == "is_admin" && c.Value == "true");

        session.ApplyAuthenticatedUser(new SessionUserInfo(
            userId,
            name,
            "",
            name,
            email,
            null,
            null,
            isAdmin
        ));

        return new AuthenticationState(user);
    }

    private static bool IsExpired(string token)
    {
        try
        {
            var claims = ParseClaimsFromJwt(token);
            var expClaim = claims.FirstOrDefault(c => c.Type == "exp")?.Value;
            if (long.TryParse(expClaim, out var expSeconds))
            {
                var expDate = DateTimeOffset.FromUnixTimeSeconds(expSeconds);
                return expDate <= DateTimeOffset.UtcNow;
            }
            return false;
        }
        catch
        {
            return true;
        }
    }

    private static IEnumerable<Claim> ParseClaimsFromJwt(string jwt)
    {
        var claims = new List<Claim>();
        var parts = jwt.Split('.');
        if (parts.Length < 2) return claims;

        var payload = parts[1];
        var jsonBytes = ParseBase64WithoutPadding(payload);
        var keyValuePairs = JsonSerializer.Deserialize<Dictionary<string, object>>(jsonBytes);

        if (keyValuePairs != null)
        {
            foreach (var kvp in keyValuePairs)
            {
                if (kvp.Value is JsonElement element && element.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in element.EnumerateArray())
                    {
                        claims.Add(new Claim(kvp.Key, item.ToString()));
                    }
                }
                else
                {
                    claims.Add(new Claim(kvp.Key, kvp.Value?.ToString() ?? ""));
                }
            }
        }

        var sub = claims.FirstOrDefault(c => c.Type == "sub")?.Value;
        if (!string.IsNullOrEmpty(sub) && !claims.Any(c => c.Type == ClaimTypes.NameIdentifier))
        {
            claims.Add(new Claim(ClaimTypes.NameIdentifier, sub));
        }

        var role = claims.FirstOrDefault(c => c.Type == "role")?.Value;
        if (!string.IsNullOrEmpty(role) && !claims.Any(c => c.Type == ClaimTypes.Role))
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        return claims;
    }

    private static byte[] ParseBase64WithoutPadding(string base64)
    {
        switch (base64.Length % 4)
        {
            case 2: base64 += "=="; break;
            case 3: base64 += "="; break;
        }
        base64 = base64.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(base64);
    }
}
