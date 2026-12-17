using Postviora.Client.Common.Models;

namespace Postviora.Client.Services.SocialAccounts;

public interface ISocialAccountsService
{
    Task<ApiResponse<List<SocialAccountResponse>>> GetAllSocialAccountsAsync(GetAllSocialAccountsRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<SocialAccountResponse>> GetSocialAccountByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ApiResponse<SocialAccountResponse>> CreateSocialAccountAsync(CreateSocialAccountRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<SocialAccountResponse>> UpdateSocialAccountAsync(Guid id, UpdateSocialAccountRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<bool>> DeleteSocialAccountAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ApiResponse<SocialAccountResponse>> ToggleSocialAccountStatusAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ApiResponse<TestSocialAccountConnectionResponse>> TestConnectionAsync(TestSocialAccountConnectionRequest request, CancellationToken cancellationToken = default);
}
