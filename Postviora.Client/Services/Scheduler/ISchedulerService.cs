using Postviora.Client.Common.Models;

namespace Postviora.Client.Services.Scheduler;

public interface ISchedulerService
{
    Task<ApiResponse<SchedulerStatusResponse>> GetSchedulerStatusAsync(CancellationToken cancellationToken = default);
    Task<ApiResponse<List<SchedulerQueueItemResponse>>> GetAllSchedulerQueueItemsAsync(GetAllSchedulerQueueRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<TriggerSchedulerRunResponse>> TriggerSchedulerRunAsync(TriggerSchedulerRunRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<SchedulerStatusResponse>> UpdateSchedulerSettingsAsync(UpdateSchedulerSettingsRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<TestGoogleConnectionResponse>> TestGoogleConnectionAsync(TestGoogleConnectionRequest request, CancellationToken cancellationToken = default);
}
