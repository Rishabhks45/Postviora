using Postviora.Api.Common.Controllers;
using Postviora.Api.Common.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Postviora.Api.Features.Posts;

[Authorize]
[Route("api/posts")]
public class PostsController(PostsService postsService) : ApiControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<PostResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ApiResponse<PostResponse>>> CreatePostAsync(
        [FromBody] CreatePostRequest request,
        CancellationToken cancellationToken)
    {
        var result = await postsService.CreatePostAsync(request, CurrentUserId, cancellationToken);

        if (request.Action == "publish_now")
        {
            var failedTargets = result.Targets.Where(t => t.Status == "failed").ToList();
            var publishedTargets = result.Targets.Where(t => t.Status == "published").ToList();

            if (publishedTargets.Count == 0 && failedTargets.Count > 0)
            {
                var errorDetail = failedTargets[0].ErrorMessage ?? "Publication to destination platform failed.";
                return ApiBadRequest($"Publishing failed: {errorDetail}");
            }

            var channelNames = string.Join(" & ", publishedTargets.Select(t => $"{t.Platform} (@{t.Username ?? t.AccountName})"));
            if (failedTargets.Count > 0)
            {
                var failDetails = string.Join(", ", failedTargets.Select(t => $"{t.Platform}: {t.ErrorMessage}"));
                return ApiOk(result, $"Published to {channelNames}, but failed on {failDetails}");
            }

            return ApiOk(result, $"Post published successfully to {channelNames}!");
        }

        var message = request.Action switch
        {
            "schedule" => "Post scheduled successfully.",
            "save_draft" => "Draft saved successfully.",
            _ => "Post created successfully."
        };
        return ApiOk(result, message);
    }

    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<PagedResponse<PostResponse>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<PagedResponse<PostResponse>>>> GetAllPostsAsync(
        [FromQuery] GetAllPostsRequest request,
        CancellationToken cancellationToken)
    {
        var result = await postsService.GetAllPostsAsync(request, cancellationToken);
        return ApiOk(result, "Posts retrieved successfully.");
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse<PostResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<PostResponse>>> GetPostByIdAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await postsService.GetPostByIdAsync(id, cancellationToken);
        return ApiOk(result, "Post details retrieved successfully.");
    }

    [HttpGet("accounts")]
    [ProducesResponseType(typeof(ApiResponse<List<SocialAccountOptionResponse>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<List<SocialAccountOptionResponse>>>> GetAvailableSocialAccountsAsync(
        CancellationToken cancellationToken)
    {
        var result = await postsService.GetAvailableSocialAccountsAsync(cancellationToken);
        return ApiOk(result, "Social accounts loaded successfully.");
    }
}
