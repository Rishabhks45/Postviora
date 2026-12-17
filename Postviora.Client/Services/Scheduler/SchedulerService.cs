using System.Net.Http.Json;
using Postviora.Client.Common.Models;

namespace Postviora.Client.Services.Scheduler;

public class SchedulerService(HttpClient httpClient) : ISchedulerService
{
    public async Task<ApiResponse<SchedulerStatusResponse>> GetSchedulerStatusAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var res = await httpClient.GetFromJsonAsync<ApiResponse<SchedulerStatusResponse>>("api/scheduler/status", cancellationToken);
            return res ?? new ApiResponse<SchedulerStatusResponse> { Success = false, Message = "Failed to load scheduler status." };
        }
        catch (Exception ex)
        {
            return new ApiResponse<SchedulerStatusResponse> { Success = false, Message = $"Error loading scheduler status: {ex.Message}" };
        }
    }

    public async Task<ApiResponse<List<SchedulerQueueItemResponse>>> GetAllSchedulerQueueItemsAsync(
        GetAllSchedulerQueueRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var queryParams = new List<string>();
            if (!string.IsNullOrWhiteSpace(request.StatusFilter))
            {
                queryParams.Add($"statusFilter={Uri.EscapeDataString(request.StatusFilter.Trim())}");
            }
            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                queryParams.Add($"search={Uri.EscapeDataString(request.Search.Trim())}");
            }

            var url = queryParams.Count > 0 ? $"api/scheduler/queue?{string.Join("&", queryParams)}" : "api/scheduler/queue";
            var res = await httpClient.GetFromJsonAsync<ApiResponse<List<SchedulerQueueItemResponse>>>(url, cancellationToken);
            return res ?? new ApiResponse<List<SchedulerQueueItemResponse>> { Success = false, Message = "Failed to load queue items." };
        }
        catch (Exception ex)
        {
            return new ApiResponse<List<SchedulerQueueItemResponse>> { Success = false, Message = $"Error loading queue items: {ex.Message}" };
        }
    }

    public async Task<ApiResponse<TriggerSchedulerRunResponse>> TriggerSchedulerRunAsync(
        TriggerSchedulerRunRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var res = await httpClient.PostAsJsonAsync("api/scheduler/trigger", request, cancellationToken);
            var body = await res.Content.ReadFromJsonAsync<ApiResponse<TriggerSchedulerRunResponse>>(cancellationToken);
            return body ?? new ApiResponse<TriggerSchedulerRunResponse> { Success = res.IsSuccessStatusCode, Message = res.ReasonPhrase ?? "Failed to trigger scheduler." };
        }
        catch (Exception ex)
        {
            return new ApiResponse<TriggerSchedulerRunResponse> { Success = false, Message = $"Error triggering scheduler: {ex.Message}" };
        }
    }

    public async Task<ApiResponse<SchedulerStatusResponse>> UpdateSchedulerSettingsAsync(
        UpdateSchedulerSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var res = await httpClient.PutAsJsonAsync("api/scheduler/settings", request, cancellationToken);
            var body = await res.Content.ReadFromJsonAsync<ApiResponse<SchedulerStatusResponse>>(cancellationToken);
            return body ?? new ApiResponse<SchedulerStatusResponse> { Success = res.IsSuccessStatusCode, Message = res.ReasonPhrase ?? "Failed to update scheduler settings." };
        }
        catch (Exception ex)
        {
            return new ApiResponse<SchedulerStatusResponse> { Success = false, Message = $"Error updating scheduler settings: {ex.Message}" };
        }
    }

    public async Task<ApiResponse<TestGoogleConnectionResponse>> TestGoogleConnectionAsync(
        TestGoogleConnectionRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var res = await httpClient.PostAsJsonAsync("api/scheduler/test-google", request, cancellationToken);
            var body = await res.Content.ReadFromJsonAsync<ApiResponse<TestGoogleConnectionResponse>>(cancellationToken);
            return body ?? new ApiResponse<TestGoogleConnectionResponse> { Success = res.IsSuccessStatusCode, Message = res.ReasonPhrase ?? "Failed to test Google Cloud connection." };
        }
        catch (Exception ex)
        {
            return new ApiResponse<TestGoogleConnectionResponse> { Success = false, Message = $"Error testing Google Cloud connection: {ex.Message}" };
        }
    }
}
