using AiChatbot.Domain.Common.Entities;
using AiChatbot.Domain.Modules.Models.Enums;

namespace AiChatbot.Domain.Modules.Models.Entities;

public sealed class ModelArtifact : BaseEntity
{
    public Guid ModelVersionId { get; private set; }
    public ModelVersion ModelVersion { get; private set; } = null!;
    public string FileName { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = "application/octet-stream";
    public string FileExtension { get; private set; } = string.Empty;
    public long TotalSize { get; private set; }
    public string FileHash { get; private set; } = string.Empty;
    public int TotalChunks { get; private set; }
    public ArtifactStatus UploadStatus { get; private set; } = ArtifactStatus.Pending;
    public DateTimeOffset CreatedAtUtc { get; private set; } = DateTimeOffset.UtcNow;
    public ICollection<ModelArtifactChunk> Chunks { get; private set; } = new List<ModelArtifactChunk>();
    private ModelArtifact() { }
    public static ModelArtifact Create(Guid versionId, string fileName, string contentType, long totalSize, string fileHash, int totalChunks) => new()
    { ModelVersionId = versionId, FileName = fileName, ContentType = contentType, FileExtension = Path.GetExtension(fileName).ToLowerInvariant(), TotalSize = totalSize, FileHash = fileHash.ToLowerInvariant(), TotalChunks = totalChunks, UploadStatus = ArtifactStatus.Uploading };
    public void BeginVerification() => UploadStatus = ArtifactStatus.Verifying;
    public void Complete() => UploadStatus = ArtifactStatus.Completed;
    public void Fail() => UploadStatus = ArtifactStatus.Failed;
}
