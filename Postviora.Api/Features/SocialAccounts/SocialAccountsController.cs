using Postviora.Api.Common.Controllers;
using Postviora.Api.Common.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Postviora.Api.Features.SocialAccounts;

[Authorize]
[Route("api/social-accounts")]
public class SocialAccountsController(SocialAccountsService socialAccountsService) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<List<SocialAccountResponse>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<List<SocialAccountResponse>>>> GetAllSocialAccountsAsync(
        [FromQuery] GetAllSocialAccountsRequest request,
        CancellationToken cancellationToken)
    {
        var accounts = await socialAccountsService.GetAllSocialAccountsAsync(request, cancellationToken);
        return ApiOk(accounts, "Social accounts loaded successfully.");
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse<SocialAccountResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<SocialAccountResponse>>> GetSocialAccountByIdAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var account = await socialAccountsService.GetSocialAccountByIdAsync(id, cancellationToken);
        return ApiOk(account, "Social account loaded successfully.");
    }

    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<SocialAccountResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ApiResponse<SocialAccountResponse>>> CreateSocialAccountAsync(
        [FromBody] CreateSocialAccountRequest request,
        CancellationToken cancellationToken)
    {
        var account = await socialAccountsService.CreateSocialAccountAsync(request, cancellationToken);
        return ApiOk(account, $"Successfully connected {account.AccountName} ({account.Platform})!");
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse<SocialAccountResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<SocialAccountResponse>>> UpdateSocialAccountAsync(
        Guid id,
        [FromBody] UpdateSocialAccountRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await socialAccountsService.UpdateSocialAccountAsync(id, request, cancellationToken);
        return ApiOk(updated, "Social account updated successfully.");
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse<bool>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteSocialAccountAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await socialAccountsService.DeleteSocialAccountAsync(id, cancellationToken);
        return ApiOk(result, "Social account removed successfully.");
    }

    [HttpPatch("{id:guid}/toggle")]
    [ProducesResponseType(typeof(ApiResponse<SocialAccountResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<SocialAccountResponse>>> ToggleSocialAccountStatusAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var updated = await socialAccountsService.ToggleSocialAccountStatusAsync(id, cancellationToken);
        var status = updated.IsActive ? "activated" : "deactivated";
        return ApiOk(updated, $"Social account has been {status}.");
    }

    [HttpPost("test-connection")]
    [ProducesResponseType(typeof(ApiResponse<TestSocialAccountConnectionResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ApiResponse<TestSocialAccountConnectionResponse>>> TestConnectionAsync(
        [FromBody] TestSocialAccountConnectionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await socialAccountsService.TestConnectionAsync(request, cancellationToken);
        return ApiOk(result, result.Message);
    }
}
