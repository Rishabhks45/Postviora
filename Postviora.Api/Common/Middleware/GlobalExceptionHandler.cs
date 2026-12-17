using Postviora.Api.Common.Exceptions;
using Postviora.Api.Common.Responses;
using Microsoft.AspNetCore.Diagnostics;

namespace Postviora.Api.Common.Middleware;

public class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var traceId = httpContext.TraceIdentifier;

        var (statusCode, message, errors, validationErrors) = exception switch
        {
            ValidationException valEx => (
                StatusCodes.Status400BadRequest,
                valEx.Message,
                valEx.Errors.Values.SelectMany(v => v).ToList(),
                valEx.Errors),

            NotFoundException notFoundEx => (
                StatusCodes.Status404NotFound,
                notFoundEx.Message,
                [notFoundEx.Message],
                null),

            UnauthorizedException unauthEx => (
                StatusCodes.Status401Unauthorized,
                unauthEx.Message,
                [unauthEx.Message],
                null),

            ForbiddenException forbEx => (
                StatusCodes.Status403Forbidden,
                forbEx.Message,
                [forbEx.Message],
                null),

            _ => (
                StatusCodes.Status500InternalServerError,
                "An unexpected server error occurred.",
                [exception.Message],
                null)
        };

        if (statusCode == StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Unhandled exception occurred. TraceId: {TraceId}", traceId);
        }
        else
        {
            logger.LogWarning("Handled exception: {Message}. Status: {StatusCode}. TraceId: {TraceId}", message, statusCode, traceId);
        }

        httpContext.Response.StatusCode = statusCode;
        httpContext.Response.ContentType = "application/json";

        var response = ApiResponse<object>.Fail(
            statusCode,
            message,
            traceId,
            errors,
            validationErrors);

        await httpContext.Response.WriteAsJsonAsync(response, cancellationToken);
        return true;
    }
}
