using AiChatbot.Domain.Common.Entities;

namespace AiChatbot.Domain.Modules.Knowledge.Entities;

public sealed class Embedding : BaseEntity
{
    public Guid DocumentChunkId { get; private set; }
    public DocumentChunk DocumentChunk { get; private set; } = null!;
    public Guid? EmbeddingModelId { get; private set; }
    public int Dimensions { get; private set; }
    public string VectorJson { get; private set; } = "[]";
    public byte[]? VectorBinary { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; } = DateTimeOffset.UtcNow;
    private Embedding() { }
    public static Embedding Create(Guid chunkId, int dimensions, string vectorJson, byte[]? vectorBinary = null, Guid? modelId = null) => new() { DocumentChunkId = chunkId, Dimensions = dimensions, VectorJson = vectorJson, VectorBinary = vectorBinary, EmbeddingModelId = modelId };
}
