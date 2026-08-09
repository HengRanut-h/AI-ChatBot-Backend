using AiChatbot.Domain.Common.Entities;

namespace AiChatbot.Domain.Modules.Knowledge.Entities;

public sealed class DocumentChunk : BaseEntity
{
    public Guid KnowledgeDocumentId { get; private set; }
    public KnowledgeDocument KnowledgeDocument { get; private set; } = null!;
    public int ChunkIndex { get; private set; }
    public string Content { get; private set; } = string.Empty;
    public int TokenCount { get; private set; }
    public int StartPosition { get; private set; }
    public int EndPosition { get; private set; }
    public string? MetadataJson { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; } = DateTimeOffset.UtcNow;
    public Embedding? Embedding { get; private set; }
    private DocumentChunk() { }
    public static DocumentChunk Create(Guid documentId, int index, string content, int start, int end, int tokenCount) => new() { KnowledgeDocumentId = documentId, ChunkIndex = index, Content = content, StartPosition = start, EndPosition = end, TokenCount = tokenCount };
}
