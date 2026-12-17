using System.Net.Http.Json;
using Postviora.Client.Common.Models;

namespace Postviora.Client.Services.Settings;

public interface ISettingsService
{
    Task<ApiResponse<AppSettingsResponse>> GetAllSettingsAsync(CancellationToken cancellationToken = default);
    Task<ApiResponse<AppSettingsResponse>> UpdateSettingsAsync(UpdateSettingsRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<TestMetaTokenResponse>> TestMetaTokenAsync(TestMetaTokenRequest request, CancellationToken cancellationToken = default);
}

public class SettingsService(HttpClient httpClient) : ISettingsService
{
    public async Task<ApiResponse<AppSettingsResponse>> GetAllSettingsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var res = await httpClient.GetFromJsonAsync<ApiResponse<AppSettingsResponse>>("api/settings", cancellationToken);
            return res ?? new ApiResponse<AppSettingsResponse> { Success = false, Message = "Failed to load settings." };
        }
        catch (Exception ex)
        {
            return new ApiResponse<AppSettingsResponse> { Success = false, Message = $"Error loading settings: {ex.Message}" };
        }
    }

    public async Task<ApiResponse<AppSettingsResponse>> UpdateSettingsAsync(UpdateSettingsRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var res = await httpClient.PutAsJsonAsync("api/settings", request, cancellationToken);
            var body = await res.Content.ReadFromJsonAsync<ApiResponse<AppSettingsResponse>>(cancellationToken);
            return body ?? new ApiResponse<AppSettingsResponse> { Success = res.IsSuccessStatusCode, Message = res.ReasonPhrase ?? "Failed to update settings." };
        }
        catch (Exception ex)
        {
            return new ApiResponse<AppSettingsResponse> { Success = false, Message = $"Error updating settings: {ex.Message}" };
        }
    }

    public async Task<ApiResponse<TestMetaTokenResponse>> TestMetaTokenAsync(TestMetaTokenRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var res = await httpClient.PostAsJsonAsync("api/settings/test-meta-token", request, cancellationToken);
            var body = await res.Content.ReadFromJsonAsync<ApiResponse<TestMetaTokenResponse>>(cancellationToken);
            return body ?? new ApiResponse<TestMetaTokenResponse> { Success = res.IsSuccessStatusCode, Message = res.ReasonPhrase ?? "Failed to test token." };
        }
        catch (Exception ex)
        {
            return new ApiResponse<TestMetaTokenResponse> { Success = false, Message = $"Error testing token: {ex.Message}" };
        }
    }
}
