namespace AiChatbot.Application.Contracts.Knowledge;
public sealed record CreateKnowledgeBaseRequest(string Name, string? Description);
public sealed record UpdateKnowledgeBaseRequest(string Name, string? Description, string Visibility);
public sealed record KnowledgeSearchRequest(string Query, int TopK = 5, double MinimumScore = 0.1);
public sealed record KnowledgeSearchItem(Guid DocumentId, Guid ChunkId, string DocumentTitle, string Content, double Score);
