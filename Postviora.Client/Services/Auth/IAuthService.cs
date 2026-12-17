using Postviora.Client.Common.Models;

namespace Postviora.Client.Services.Auth;

public interface IAuthService
{
    Task<ApiResponse<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<AuthResponse>> RefreshTokenAsync(RefreshTokenRequest request, CancellationToken cancellationToken = default);
    Task<CurrentUserResponse?> GetCurrentUserAsync(CancellationToken cancellationToken = default);
    Task<ApiResponse<LogoutResponse>> LogoutAsync(LogoutRequest request, CancellationToken cancellationToken = default);
}
