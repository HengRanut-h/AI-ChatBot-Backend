using System.Text.Json;
using AiChatbot.Application.Abstractions.Knowledge;
using AiChatbot.Domain.Modules.Knowledge.Enums;
using AiChatbot.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AiChatbot.Api.Services;

public sealed class KnowledgeSearchService(ApplicationDbContext db, IEmbeddingService embeddings) : IKnowledgeSearchService
{
    public async Task<IReadOnlyList<KnowledgeSearchResult>> SearchAsync(Guid knowledgeBaseId, string query, int topK, double minimumScore, CancellationToken cancellationToken)
    {
        topK = Math.Clamp(topK, 1, 20);
        var queryVector = await embeddings.GenerateAsync(query, cancellationToken);
        var rows = await db.DocumentChunks.AsNoTracking()
            .Where(x => x.KnowledgeDocument.KnowledgeBaseId == knowledgeBaseId && x.KnowledgeDocument.ProcessingStatus == DocumentProcessingStatus.Completed && x.Embedding != null)
            .Select(x => new { Chunk = x, x.KnowledgeDocument.Title, Vector = x.Embedding!.VectorJson })
            .ToListAsync(cancellationToken);

        return rows.Select(row =>
            {
                float[] vector;
                try { vector = JsonSerializer.Deserialize<float[]>(row.Vector) ?? []; }
                catch { vector = []; }
                var score = embeddings.CosineSimilarity(queryVector, vector);
                return new KnowledgeSearchResult(row.Chunk.KnowledgeDocumentId, row.Chunk.Id, row.Title, row.Chunk.Content, score);
            })
            .Where(x => x.Score >= minimumScore)
            .OrderByDescending(x => x.Score)
            .Take(topK)
            .ToList();
    }
}
