using Postviora.Api.Common.Controllers;
using Postviora.Api.Common.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Postviora.Api.Features.MediaLibrary;

[Authorize]
[Route("api/media")]
public class MediaLibraryController(MediaLibraryService mediaLibraryService) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<PagedResponse<MediaItemResponse>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<PagedResponse<MediaItemResponse>>>> GetAllMediaItemsAsync(
        [FromQuery] GetAllMediaItemsRequest request,
        CancellationToken cancellationToken)
    {
        var result = await mediaLibraryService.GetAllMediaItemsAsync(request, cancellationToken);
        return ApiOk(result, "Media assets retrieved successfully.");
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse<MediaItemResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<MediaItemResponse>>> GetMediaItemByIdAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await mediaLibraryService.GetMediaItemByIdAsync(id, cancellationToken);
        return ApiOk(result, "Media asset details retrieved successfully.");
    }

    [HttpPost("scan")]
    [ProducesResponseType(typeof(ApiResponse<ScanFolderResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ApiResponse<ScanFolderResponse>>> ScanFolderAsync(
        [FromBody] ScanFolderRequest request,
        CancellationToken cancellationToken)
    {
        var result = await mediaLibraryService.ScanFolderAsync(request, cancellationToken);
        return ApiOk(result, result.Message);
    }

    [HttpGet("stats")]
    [ProducesResponseType(typeof(ApiResponse<MediaLibraryStatsResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<MediaLibraryStatsResponse>>> GetMediaStatsAsync(
        CancellationToken cancellationToken)
    {
        var stats = await mediaLibraryService.GetMediaStatsAsync(cancellationToken);
        return ApiOk(stats, "Media library statistics retrieved successfully.");
    }

    [AllowAnonymous]
    [HttpGet("{id:guid}/preview")]
    [ResponseCache(Duration = 86400, Location = ResponseCacheLocation.Client)]
    public async Task<IActionResult> GetMediaPreviewAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var fileStreamResponse = await mediaLibraryService.GetMediaFileStreamAsync(id, cancellationToken);
        return File(fileStreamResponse.Stream, fileStreamResponse.MimeType, enableRangeProcessing: true);
    }
}
