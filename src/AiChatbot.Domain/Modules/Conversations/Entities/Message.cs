using AiChatbot.Domain.Common.Entities;
using AiChatbot.Domain.Modules.Conversations.Enums;

namespace AiChatbot.Domain.Modules.Conversations.Entities;

public sealed class Message : AuditableEntity
{
    public Guid ConversationId { get; private set; }
    public Conversation Conversation { get; private set; } = null!;
    public Guid? UserId { get; private set; }
    public Guid? ParentMessageId { get; private set; }
    public Message? ParentMessage { get; private set; }
    public MessageRole Role { get; private set; }
    public string Content { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = "text/markdown";
    public MessageStatus Status { get; private set; } = MessageStatus.Pending;
    public Guid? AiModelId { get; private set; }
    public int InputTokenCount { get; private set; }
    public int OutputTokenCount { get; private set; }
    public int PromptTokenCount { get; private set; }
    public int CompletionTokenCount { get; private set; }
    public int TotalTokenCount { get; private set; }
    public long? ProcessingDurationMs { get; private set; }
    public string? ErrorCode { get; private set; }
    public string? ErrorMessage { get; private set; }
    public bool IsEdited { get; private set; }
    public DateTimeOffset? EditedAtUtc { get; private set; }
    public ICollection<MessageAttachment> Attachments { get; private set; } = new List<MessageAttachment>();

    private Message() { }
    public static Message Create(Guid conversationId, Guid? userId, MessageRole role, string content, Guid? modelId = null, Guid? parentMessageId = null) => new()
    { ConversationId = conversationId, UserId = userId, Role = role, Content = content, AiModelId = modelId, ParentMessageId = parentMessageId, Status = MessageStatus.Pending };
    public void MarkProcessing() => Status = MessageStatus.Processing;
    public void Complete(string content, int promptTokens = 0, int completionTokens = 0, long? durationMs = null)
    {
        Content = content; PromptTokenCount = promptTokens; CompletionTokenCount = completionTokens; InputTokenCount = promptTokens; OutputTokenCount = completionTokens; TotalTokenCount = promptTokens + completionTokens; ProcessingDurationMs = durationMs; Status = MessageStatus.Completed; MarkUpdated();
    }
    public void Fail(string code, string message) { Status = MessageStatus.Failed; ErrorCode = code; ErrorMessage = message; MarkUpdated(); }
    public void Cancel() { Status = MessageStatus.Cancelled; MarkUpdated(); }
    public void Edit(string content) { Content = content; IsEdited = true; EditedAtUtc = DateTimeOffset.UtcNow; Status = MessageStatus.Completed; MarkUpdated(UserId); }
}
