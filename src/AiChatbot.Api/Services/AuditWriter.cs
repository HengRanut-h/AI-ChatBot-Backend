using System.Text.Json;
using AiChatbot.Domain.Modules.Administration.Entities;
using AiChatbot.Persistence;

namespace AiChatbot.Api.Services;

public sealed class AuditWriter(ApplicationDbContext db, IHttpContextAccessor accessor)
{
    public async Task WriteAsync(Guid? userId, string action, string entityName, object? entityId, object? oldValues, object? newValues, CancellationToken cancellationToken)
    {
        var http = accessor.HttpContext;
        db.AuditLogs.Add(AuditLog.Create(
            userId,
            action,
            entityName,
            entityId?.ToString(),
            oldValues is null ? null : JsonSerializer.Serialize(oldValues),
            newValues is null ? null : JsonSerializer.Serialize(newValues),
            http?.Connection.RemoteIpAddress?.ToString(),
            http?.Request.Headers.UserAgent.ToString(),
            http?.TraceIdentifier));
        await db.SaveChangesAsync(cancellationToken);
    }
}
