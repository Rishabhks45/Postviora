using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Postviora.Api.Common.Exceptions;
using Postviora.Api.Common.Responses;
using Microsoft.AspNetCore.Mvc;

namespace Postviora.Api.Common.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public abstract class ApiControllerBase : ControllerBase
{
    protected ObjectResult ApiOk<T>(T? data, string message = "Request completed successfully.") =>
        ToResult(ApiResponse<T>.Ok(data, StatusCodes.Status200OK, message, TraceId));

    protected ObjectResult ApiOk(string message = "Request completed successfully.") =>
        ToResult(ApiResponse<object>.Ok(null, StatusCodes.Status200OK, message, TraceId));

    protected ObjectResult ApiForbidden(string message = "You do not have permission to access this resource.") =>
        ToResult(ApiResponse<object>.Fail(StatusCodes.Status403Forbidden, message, TraceId));

    protected ObjectResult ApiBadRequest(
        string message = "One or more validation errors occurred.",
        IReadOnlyDictionary<string, string[]>? validationErrors = null,
        IReadOnlyList<string>? errors = null) =>
        ToResult(ApiResponse<object>.Fail(StatusCodes.Status400BadRequest, message, TraceId, errors, validationErrors));

    protected Guid CurrentUserId
    {
        get
        {
            var value = User.FindFirstValue(JwtRegisteredClaimNames.Sub)
                        ?? User.FindFirstValue(ClaimTypes.NameIdentifier);

            return Guid.TryParse(value, out var userId)
                ? userId
                : throw new UnauthorizedException("Invalid user token.");
        }
    }

    private string TraceId => HttpContext.TraceIdentifier;

    private ObjectResult ToResult<T>(ApiResponse<T> response) =>
        StatusCode(response.StatusCode, response);
}
