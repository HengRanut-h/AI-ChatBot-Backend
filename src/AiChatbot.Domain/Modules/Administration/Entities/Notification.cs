using AiChatbot.Domain.Common.Entities;
namespace AiChatbot.Domain.Modules.Administration.Entities;
public sealed class Notification : BaseEntity
{
    public Guid UserId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Message { get; private set; } = string.Empty;
    public string Type { get; private set; } = "Info";
    public string? ActionUrl { get; private set; }
    public bool IsRead { get; private set; }
    public DateTimeOffset? ReadAtUtc { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; } = DateTimeOffset.UtcNow;
    private Notification() { }
    public static Notification Create(Guid userId, string title, string message, string type = "Info", string? actionUrl = null) => new() { UserId = userId, Title = title, Message = message, Type = type, ActionUrl = actionUrl };
    public void MarkRead() { IsRead = true; ReadAtUtc = DateTimeOffset.UtcNow; }
}
