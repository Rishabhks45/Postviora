using System.Net.Http.Json;
using Postviora.Client.Common.Models;

namespace Postviora.Client.Services.Auth;

public class AuthService(HttpClient httpClient) : IAuthService
{
    public async Task<ApiResponse<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var res = await httpClient.PostAsJsonAsync("api/auth/login", request, cancellationToken);
            var body = await res.Content.ReadFromJsonAsync<ApiResponse<AuthResponse>>(cancellationToken);
            if (body != null)
            {
                return body;
            }

            return new ApiResponse<AuthResponse>
            {
                Success = false,
                StatusCode = (int)res.StatusCode,
                Message = "Unexpected response from server."
            };
        }
        catch (Exception ex)
        {
            return new ApiResponse<AuthResponse>
            {
                Success = false,
                StatusCode = 500,
                Message = $"Connection failed: {ex.Message}",
                Errors = [ex.Message]
            };
        }
    }

    public async Task<ApiResponse<AuthResponse>> RefreshTokenAsync(RefreshTokenRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var res = await httpClient.PostAsJsonAsync("api/auth/refresh", request, cancellationToken);
            var body = await res.Content.ReadFromJsonAsync<ApiResponse<AuthResponse>>(cancellationToken);
            if (body != null)
            {
                return body;
            }

            return new ApiResponse<AuthResponse>
            {
                Success = false,
                StatusCode = (int)res.StatusCode,
                Message = "Unexpected response from server."
            };
        }
        catch (Exception ex)
        {
            return new ApiResponse<AuthResponse>
            {
                Success = false,
                StatusCode = 500,
                Message = $"Connection failed: {ex.Message}",
                Errors = [ex.Message]
            };
        }
    }

    public async Task<CurrentUserResponse?> GetCurrentUserAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var res = await httpClient.GetFromJsonAsync<ApiResponse<CurrentUserResponse>>("api/auth/me", cancellationToken);
            return res?.Data;
        }
        catch
        {
            return null;
        }
    }

    public async Task<ApiResponse<LogoutResponse>> LogoutAsync(LogoutRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var res = await httpClient.PostAsJsonAsync("api/auth/logout", request, cancellationToken);
            var body = await res.Content.ReadFromJsonAsync<ApiResponse<LogoutResponse>>(cancellationToken);
            if (body != null)
            {
                return body;
            }

            return new ApiResponse<LogoutResponse>
            {
                Success = res.IsSuccessStatusCode,
                StatusCode = (int)res.StatusCode,
                Message = "Logout processed."
            };
        }
        catch (Exception ex)
        {
            return new ApiResponse<LogoutResponse>
            {
                Success = false,
                StatusCode = 500,
                Message = $"Logout request failed: {ex.Message}",
                Errors = [ex.Message]
            };
        }
    }
}
