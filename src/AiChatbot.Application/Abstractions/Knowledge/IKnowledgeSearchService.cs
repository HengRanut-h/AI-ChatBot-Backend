namespace AiChatbot.Application.Abstractions.Knowledge;
public sealed record KnowledgeSearchResult(Guid DocumentId, Guid ChunkId, string DocumentTitle, string Content, double Score);
public interface IKnowledgeSearchService
{
    Task<IReadOnlyList<KnowledgeSearchResult>> SearchAsync(Guid knowledgeBaseId, string query, int topK, double minimumScore, CancellationToken cancellationToken);
}
