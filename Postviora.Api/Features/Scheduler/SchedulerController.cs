using Postviora.Api.Common.Controllers;
using Postviora.Api.Common.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Postviora.Api.Features.Scheduler;

[Authorize]
[Route("api/scheduler")]
public class SchedulerController(SchedulerService schedulerService) : ApiControllerBase
{
    [HttpGet("status")]
    [ProducesResponseType(typeof(ApiResponse<SchedulerStatusResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<SchedulerStatusResponse>>> GetSchedulerStatusAsync(CancellationToken cancellationToken)
    {
        var status = await schedulerService.GetSchedulerStatusAsync(cancellationToken);
        return ApiOk(status, "Scheduler status loaded successfully.");
    }

    [HttpGet("queue")]
    [ProducesResponseType(typeof(ApiResponse<List<SchedulerQueueItemResponse>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<List<SchedulerQueueItemResponse>>>> GetAllSchedulerQueueItemsAsync(
        [FromQuery] GetAllSchedulerQueueRequest request,
        CancellationToken cancellationToken)
    {
        var items = await schedulerService.GetAllSchedulerQueueItemsAsync(request, cancellationToken);
        return ApiOk(items, $"Loaded {items.Count} queue items.");
    }

    [HttpPost("trigger")]
    [ProducesResponseType(typeof(ApiResponse<TriggerSchedulerRunResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<TriggerSchedulerRunResponse>>> TriggerSchedulerRunAsync(
        [FromBody] TriggerSchedulerRunRequest request,
        CancellationToken cancellationToken)
    {
        var result = await schedulerService.ProcessNextQueueItemAsync(request.RowIndex, CurrentUserId, cancellationToken);
        if (result.Success)
        {
            return ApiOk(result, result.Message);
        }

        return ApiBadRequest(result.Message);
    }

    [HttpPut("settings")]
    [ProducesResponseType(typeof(ApiResponse<SchedulerStatusResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<SchedulerStatusResponse>>> UpdateSchedulerSettingsAsync(
        [FromBody] UpdateSchedulerSettingsRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await schedulerService.UpdateSchedulerSettingsAsync(request, cancellationToken);
        return ApiOk(updated, "Scheduler settings updated successfully.");
    }

    [HttpPost("test-google")]
    [ProducesResponseType(typeof(ApiResponse<TestGoogleConnectionResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<TestGoogleConnectionResponse>>> TestGoogleConnectionAsync(
        [FromBody] TestGoogleConnectionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await schedulerService.TestGoogleConnectionAsync(request, cancellationToken);
        if (result.Success)
        {
            return ApiOk(result, result.Message);
        }

        return ApiBadRequest(result.Message);
    }
}
