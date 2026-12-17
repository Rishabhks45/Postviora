using Postviora.Api.Common.Controllers;
using Postviora.Api.Common.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Postviora.Api.Features.Settings;

[Authorize]
[Route("api/settings")]
public class SettingsController(SettingsService settingsService) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<AppSettingsResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<AppSettingsResponse>>> GetAllSettingsAsync(CancellationToken cancellationToken)
    {
        var settings = await settingsService.GetAllSettingsAsync(cancellationToken);
        return ApiOk(settings, "Application settings loaded successfully.");
    }

    [HttpPut]
    [ProducesResponseType(typeof(ApiResponse<AppSettingsResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ApiResponse<AppSettingsResponse>>> UpdateSettingsAsync(
        [FromBody] UpdateSettingsRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await settingsService.UpdateSettingsAsync(request, cancellationToken);
        return ApiOk(updated, "Settings updated successfully.");
    }

    [HttpPost("test-meta-token")]
    [ProducesResponseType(typeof(ApiResponse<TestMetaTokenResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ApiResponse<TestMetaTokenResponse>>> TestMetaTokenAsync(
        [FromBody] TestMetaTokenRequest request,
        CancellationToken cancellationToken)
    {
        var result = await settingsService.TestMetaTokenAsync(request, cancellationToken);
        return ApiOk(result, result.Message);
    }
}
