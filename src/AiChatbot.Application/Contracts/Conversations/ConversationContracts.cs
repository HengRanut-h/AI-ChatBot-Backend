namespace AiChatbot.Application.Contracts.Conversations;

public sealed record CreateConversationRequest(string? Title, Guid? ModelId, Guid? KnowledgeBaseId);
public sealed record UpdateConversationRequest(string Title, Guid? ModelId, Guid? KnowledgeBaseId);
public sealed record ConversationResponse(Guid Id, string Title, string Status, bool IsPinned, bool IsArchived, bool IsShared, string? ShareToken, Guid? ModelId, Guid? KnowledgeBaseId, DateTimeOffset CreatedAtUtc, DateTimeOffset? LastMessageAtUtc, int TotalMessages);
public sealed record SendMessageRequest(string Content, Guid? ModelId, Guid? ParentMessageId, decimal Temperature = 0.7m, int MaximumOutputTokens = 1024);
public sealed record UpdateMessageRequest(string Content);
public sealed record MessageResponse(Guid Id, Guid ConversationId, string Role, string Content, string Status, Guid? ModelId, int TotalTokenCount, long? ProcessingDurationMs, DateTimeOffset CreatedAtUtc, bool IsEdited);
public sealed record FeedbackRequest(int? Rating, string Type, string? Comment);
