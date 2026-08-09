using AiChatbot.Domain.Common.Entities;

namespace AiChatbot.Domain.Modules.Models.Entities;

public sealed class ModelArtifactChunk : BaseEntity
{
    public Guid ModelArtifactId { get; private set; }
    public ModelArtifact ModelArtifact { get; private set; } = null!;
    public int ChunkIndex { get; private set; }
    public int ChunkSize { get; private set; }
    public string ChunkHash { get; private set; } = string.Empty;
    public byte[] BinaryData { get; private set; } = [];
    public DateTimeOffset CreatedAtUtc { get; private set; } = DateTimeOffset.UtcNow;
    private ModelArtifactChunk() { }
    public static ModelArtifactChunk Create(Guid artifactId, int index, byte[] data, string hash) => new() { ModelArtifactId = artifactId, ChunkIndex = index, ChunkSize = data.Length, BinaryData = data, ChunkHash = hash.ToLowerInvariant() };
}
