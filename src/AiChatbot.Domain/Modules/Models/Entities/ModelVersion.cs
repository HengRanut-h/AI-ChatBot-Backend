using AiChatbot.Domain.Common.Entities;
using AiChatbot.Domain.Modules.Models.Enums;

namespace AiChatbot.Domain.Modules.Models.Entities;

public sealed class ModelVersion : BaseEntity
{
    public Guid ModelId { get; private set; }
    public AiModel Model { get; private set; } = null!;
    public string VersionName { get; private set; } = string.Empty;
    public int VersionNumber { get; private set; }
    public string? Description { get; private set; }
    public ModelVersionStatus Status { get; private set; } = ModelVersionStatus.Draft;
    public long? FileSize { get; private set; }
    public string? FileHash { get; private set; }
    public string? Format { get; private set; }
    public string? Quantization { get; private set; }
    public int? ContextWindow { get; private set; }
    public Guid? CreatedByUserId { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ActivatedAtUtc { get; private set; }
    public DateTimeOffset? DeprecatedAtUtc { get; private set; }
    public ICollection<ModelArtifact> Artifacts { get; private set; } = new List<ModelArtifact>();
    private ModelVersion() { }
    public static ModelVersion Create(Guid modelId, string versionName, int versionNumber, Guid? userId = null) => new() { ModelId = modelId, VersionName = versionName.Trim(), VersionNumber = versionNumber, CreatedByUserId = userId };
    public void MarkReady(long fileSize, string fileHash, string? format = null) { FileSize = fileSize; FileHash = fileHash; Format = format; Status = ModelVersionStatus.Ready; }
    public void MarkExternalReady(string format = "external") { Format = format; Status = ModelVersionStatus.Ready; }
    public void Activate() { Status = ModelVersionStatus.Active; ActivatedAtUtc = DateTimeOffset.UtcNow; }
    public void Fail() => Status = ModelVersionStatus.Failed;
}
