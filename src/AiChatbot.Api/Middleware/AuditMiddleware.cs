using System.Security.Claims;
using AiChatbot.Domain.Modules.Administration.Entities;
using AiChatbot.Persistence;

namespace AiChatbot.Api.Middleware;

public sealed class AuditMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        await next(context);

        if (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method) || HttpMethods.IsOptions(context.Request.Method))
            return;

        try
        {
            var db = context.RequestServices.GetRequiredService<ApplicationDbContext>();
            Guid? userId = Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var parsed) ? parsed : null;
            db.AuditLogs.Add(AuditLog.Create(
                userId,
                $"{context.Request.Method} {context.Request.Path}",
                "HttpRequest",
                null,
                null,
                System.Text.Json.JsonSerializer.Serialize(new { statusCode = context.Response.StatusCode }),
                context.Connection.RemoteIpAddress?.ToString(),
                context.Request.Headers.UserAgent.ToString(),
                context.TraceIdentifier));
            await db.SaveChangesAsync(context.RequestAborted);
        }
        catch
        {
            // Audit persistence must never replace the original API response.
        }
    }
}
