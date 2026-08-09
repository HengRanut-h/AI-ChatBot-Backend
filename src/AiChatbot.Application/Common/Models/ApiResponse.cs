namespace AiChatbot.Application.Common.Models;

public sealed record ApiResponse<T>(bool Success, string Message, T? Data, object? Errors, string? TraceId)
{
    public static ApiResponse<T> Ok(T data, string message = "Request completed successfully.", string? traceId = null) => new(true, message, data, null, traceId);
    public static ApiResponse<T> Fail(string message, object? errors = null, string? traceId = null) => new(false, message, default, errors, traceId);
}
