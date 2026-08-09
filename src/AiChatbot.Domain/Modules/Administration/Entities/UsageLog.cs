using AiChatbot.Domain.Common.Entities;
namespace AiChatbot.Domain.Modules.Administration.Entities;
public sealed class UsageLog : BaseEntity
{
    public Guid? UserId { get; private set; }
    public Guid? ConversationId { get; private set; }
    public Guid? MessageId { get; private set; }
    public Guid? ModelId { get; private set; }
    public string Provider { get; private set; } = string.Empty;
    public string Operation { get; private set; } = "Chat";
    public int PromptTokens { get; private set; }
    public int CompletionTokens { get; private set; }
    public int TotalTokens { get; private set; }
    public long DurationMilliseconds { get; private set; }
    public bool Succeeded { get; private set; }
    public string? ErrorCode { get; private set; }
    public DateTimeOffset OccurredAtUtc { get; private set; } = DateTimeOffset.UtcNow;
    private UsageLog() { }
    public static UsageLog Create(Guid? userId, Guid? conversationId, Guid? messageId, Guid? modelId, string provider, int promptTokens, int completionTokens, long durationMs, bool succeeded, string? errorCode = null) => new() { UserId = userId, ConversationId = conversationId, MessageId = messageId, ModelId = modelId, Provider = provider, PromptTokens = promptTokens, CompletionTokens = completionTokens, TotalTokens = promptTokens + completionTokens, DurationMilliseconds = durationMs, Succeeded = succeeded, ErrorCode = errorCode };
}
