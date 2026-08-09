using AiChatbot.Domain.Common.Entities;
using AiChatbot.Domain.Modules.Conversations.Enums;

namespace AiChatbot.Domain.Modules.Conversations.Entities;

public sealed class Conversation : AuditableEntity
{
    public Guid UserId { get; private set; }
    public string Title { get; private set; } = "New conversation";
    public string Slug { get; private set; } = Guid.NewGuid().ToString("N");
    public string? Summary { get; private set; }
    public Guid? AiModelId { get; private set; }
    public Guid? SystemPromptId { get; private set; }
    public Guid? KnowledgeBaseId { get; private set; }
    public ConversationStatus Status { get; private set; } = ConversationStatus.Active;
    public bool IsPinned { get; private set; }
    public bool IsArchived { get; private set; }
    public bool IsShared { get; private set; }
    public string? ShareToken { get; private set; }
    public DateTimeOffset? SharedAtUtc { get; private set; }
    public DateTimeOffset? LastMessageAtUtc { get; private set; }
    public int TotalMessages { get; private set; }
    public long TotalInputTokens { get; private set; }
    public long TotalOutputTokens { get; private set; }
    public ICollection<Message> Messages { get; private set; } = new List<Message>();

    private Conversation() { }
    public static Conversation Create(Guid userId, string? title = null, Guid? modelId = null, Guid? knowledgeBaseId = null) => new()
    {
        UserId = userId,
        Title = string.IsNullOrWhiteSpace(title) ? "New conversation" : title.Trim(),
        AiModelId = modelId,
        KnowledgeBaseId = knowledgeBaseId
    };
    public void Rename(string title) { Title = title.Trim(); MarkUpdated(UserId); }
    public void Pin(bool pinned) { IsPinned = pinned; MarkUpdated(UserId); }
    public void Archive(bool archived) { IsArchived = archived; Status = archived ? ConversationStatus.Archived : ConversationStatus.Active; MarkUpdated(UserId); }
    public string Share() { IsShared = true; ShareToken ??= Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24)).ToLowerInvariant(); SharedAtUtc = DateTimeOffset.UtcNow; MarkUpdated(UserId); return ShareToken; }
    public void Unshare() { IsShared = false; ShareToken = null; SharedAtUtc = null; MarkUpdated(UserId); }
    public void SetModel(Guid? modelId) { AiModelId = modelId; MarkUpdated(UserId); }
    public void SetKnowledgeBase(Guid? knowledgeBaseId) { KnowledgeBaseId = knowledgeBaseId; MarkUpdated(UserId); }
    public void SetSummary(string? summary) { Summary = summary; MarkUpdated(); }
    public void RecordMessage(int inputTokens, int outputTokens) { TotalMessages++; TotalInputTokens += inputTokens; TotalOutputTokens += outputTokens; LastMessageAtUtc = DateTimeOffset.UtcNow; MarkUpdated(); }
}
