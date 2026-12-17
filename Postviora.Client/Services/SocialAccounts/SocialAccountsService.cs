using System.Net.Http.Json;
using Postviora.Client.Common.Models;

namespace Postviora.Client.Services.SocialAccounts;

public class SocialAccountsService(HttpClient httpClient) : ISocialAccountsService
{
    public async Task<ApiResponse<List<SocialAccountResponse>>> GetAllSocialAccountsAsync(
        GetAllSocialAccountsRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var queryParams = new List<string>();
            if (!string.IsNullOrWhiteSpace(request.Platform))
            {
                queryParams.Add($"platform={Uri.EscapeDataString(request.Platform.Trim())}");
            }
            if (request.IsActive.HasValue)
            {
                queryParams.Add($"isActive={request.IsActive.Value.ToString().ToLowerInvariant()}");
            }
            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                queryParams.Add($"search={Uri.EscapeDataString(request.Search.Trim())}");
            }

            var url = queryParams.Count > 0
                ? $"api/social-accounts?{string.Join("&", queryParams)}"
                : "api/social-accounts";

            var res = await httpClient.GetFromJsonAsync<ApiResponse<List<SocialAccountResponse>>>(url, cancellationToken);
            return res ?? new ApiResponse<List<SocialAccountResponse>> { Success = false, Message = "Failed to load social accounts." };
        }
        catch (Exception ex)
        {
            return new ApiResponse<List<SocialAccountResponse>> { Success = false, Message = $"Error loading social accounts: {ex.Message}" };
        }
    }

    public async Task<ApiResponse<SocialAccountResponse>> GetSocialAccountByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var res = await httpClient.GetFromJsonAsync<ApiResponse<SocialAccountResponse>>($"api/social-accounts/{id}", cancellationToken);
            return res ?? new ApiResponse<SocialAccountResponse> { Success = false, Message = "Failed to load social account." };
        }
        catch (Exception ex)
        {
            return new ApiResponse<SocialAccountResponse> { Success = false, Message = $"Error loading social account: {ex.Message}" };
        }
    }

    public async Task<ApiResponse<SocialAccountResponse>> CreateSocialAccountAsync(
        CreateSocialAccountRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var res = await httpClient.PostAsJsonAsync("api/social-accounts", request, cancellationToken);
            var body = await res.Content.ReadFromJsonAsync<ApiResponse<SocialAccountResponse>>(cancellationToken);
            return body ?? new ApiResponse<SocialAccountResponse> { Success = res.IsSuccessStatusCode, Message = res.ReasonPhrase ?? "Failed to connect social account." };
        }
        catch (Exception ex)
        {
            return new ApiResponse<SocialAccountResponse> { Success = false, Message = $"Error connecting social account: {ex.Message}" };
        }
    }

    public async Task<ApiResponse<SocialAccountResponse>> UpdateSocialAccountAsync(
        Guid id,
        UpdateSocialAccountRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var res = await httpClient.PutAsJsonAsync($"api/social-accounts/{id}", request, cancellationToken);
            var body = await res.Content.ReadFromJsonAsync<ApiResponse<SocialAccountResponse>>(cancellationToken);
            return body ?? new ApiResponse<SocialAccountResponse> { Success = res.IsSuccessStatusCode, Message = res.ReasonPhrase ?? "Failed to update social account." };
        }
        catch (Exception ex)
        {
            return new ApiResponse<SocialAccountResponse> { Success = false, Message = $"Error updating social account: {ex.Message}" };
        }
    }

    public async Task<ApiResponse<bool>> DeleteSocialAccountAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var res = await httpClient.DeleteAsync($"api/social-accounts/{id}", cancellationToken);
            var body = await res.Content.ReadFromJsonAsync<ApiResponse<bool>>(cancellationToken);
            return body ?? new ApiResponse<bool> { Success = res.IsSuccessStatusCode, Message = res.ReasonPhrase ?? "Failed to remove social account." };
        }
        catch (Exception ex)
        {
            return new ApiResponse<bool> { Success = false, Message = $"Error removing social account: {ex.Message}" };
        }
    }

    public async Task<ApiResponse<SocialAccountResponse>> ToggleSocialAccountStatusAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var res = await httpClient.PatchAsync($"api/social-accounts/{id}/toggle", null, cancellationToken);
            var body = await res.Content.ReadFromJsonAsync<ApiResponse<SocialAccountResponse>>(cancellationToken);
            return body ?? new ApiResponse<SocialAccountResponse> { Success = res.IsSuccessStatusCode, Message = res.ReasonPhrase ?? "Failed to update status." };
        }
        catch (Exception ex)
        {
            return new ApiResponse<SocialAccountResponse> { Success = false, Message = $"Error updating status: {ex.Message}" };
        }
    }

    public async Task<ApiResponse<TestSocialAccountConnectionResponse>> TestConnectionAsync(
        TestSocialAccountConnectionRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var res = await httpClient.PostAsJsonAsync("api/social-accounts/test-connection", request, cancellationToken);
            var body = await res.Content.ReadFromJsonAsync<ApiResponse<TestSocialAccountConnectionResponse>>(cancellationToken);
            return body ?? new ApiResponse<TestSocialAccountConnectionResponse> { Success = res.IsSuccessStatusCode, Message = res.ReasonPhrase ?? "Failed to test connection." };
        }
        catch (Exception ex)
        {
            return new ApiResponse<TestSocialAccountConnectionResponse> { Success = false, Message = $"Error testing connection: {ex.Message}" };
        }
    }
}
