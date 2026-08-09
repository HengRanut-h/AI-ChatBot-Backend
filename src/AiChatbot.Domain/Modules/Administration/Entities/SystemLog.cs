using AiChatbot.Domain.Common.Entities;
using AiChatbot.Domain.Modules.Administration.Enums;
namespace AiChatbot.Domain.Modules.Administration.Entities;
public sealed class SystemLog : BaseEntity
{
    public SystemLogLevel Level { get; private set; }
    public string Category { get; private set; } = string.Empty;
    public string Message { get; private set; } = string.Empty;
    public string? Exception { get; private set; }
    public string? PropertiesJson { get; private set; }
    public string? TraceId { get; private set; }
    public string? RequestPath { get; private set; }
    public string? RequestMethod { get; private set; }
    public int? StatusCode { get; private set; }
    public DateTimeOffset OccurredAtUtc { get; private set; } = DateTimeOffset.UtcNow;
    private SystemLog() { }
    public static SystemLog Create(SystemLogLevel level, string category, string message, string? exception = null, string? traceId = null, string? path = null, string? method = null, int? statusCode = null) => new() { Level = level, Category = category, Message = message, Exception = exception, TraceId = traceId, RequestPath = path, RequestMethod = method, StatusCode = statusCode };
}
