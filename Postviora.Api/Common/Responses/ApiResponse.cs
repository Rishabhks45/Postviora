using System.Text.Json.Serialization;

namespace Postviora.Api.Common.Responses;

public sealed class ApiResponse<T>
{
    public bool Success { get; init; }

    public int StatusCode { get; init; }

    public string Message { get; init; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public T? Data { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IReadOnlyList<string> Errors { get; init; } = [];

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IReadOnlyDictionary<string, string[]>? ValidationErrors { get; init; }

    public string TraceId { get; init; } = string.Empty;

    public DateTime Timestamp { get; init; }

    public static ApiResponse<T> Ok(T? data, int statusCode, string message, string traceId) =>
        new()
        {
            Success = true,
            StatusCode = statusCode,
            Message = message,
            Data = data,
            Errors = [],
            TraceId = traceId,
            Timestamp = DateTime.UtcNow
        };

    public static ApiResponse<T> Fail(
        int statusCode,
        string message,
        string traceId,
        IReadOnlyList<string>? errors = null,
        IReadOnlyDictionary<string, string[]>? validationErrors = null) =>
        new()
        {
            Success = false,
            StatusCode = statusCode,
            Message = message,
            Errors = errors is { Count: > 0 } ? errors : [message],
            ValidationErrors = validationErrors is { Count: > 0 } ? validationErrors : null,
            TraceId = traceId,
            Timestamp = DateTime.UtcNow
        };
}
