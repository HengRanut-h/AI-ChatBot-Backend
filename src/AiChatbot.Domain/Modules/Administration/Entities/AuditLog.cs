using AiChatbot.Domain.Common.Entities;
namespace AiChatbot.Domain.Modules.Administration.Entities;
public sealed class AuditLog : BaseEntity
{
    public Guid? UserId { get; private set; }
    public string Action { get; private set; } = string.Empty;
    public string EntityName { get; private set; } = string.Empty;
    public string? EntityId { get; private set; }
    public string? OldValuesJson { get; private set; }
    public string? NewValuesJson { get; private set; }
    public string? IpAddress { get; private set; }
    public string? UserAgent { get; private set; }
    public string? CorrelationId { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; } = DateTimeOffset.UtcNow;
    private AuditLog() { }
    public static AuditLog Create(Guid? userId, string action, string entityName, string? entityId, string? oldJson, string? newJson, string? ip, string? userAgent, string? correlationId) => new() { UserId = userId, Action = action, EntityName = entityName, EntityId = entityId, OldValuesJson = oldJson, NewValuesJson = newJson, IpAddress = ip, UserAgent = userAgent, CorrelationId = correlationId };
}
