using AiChatbot.Domain.Common.Entities;
using AiChatbot.Domain.Modules.Training.Enums;

namespace AiChatbot.Domain.Modules.Training.Entities;

public sealed class TrainingDataset : BaseEntity
{
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public string DatasetType { get; private set; } = "Instruction";
    public TrainingDatasetFormat Format { get; private set; }
    public string OriginalFileName { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = string.Empty;
    public long FileSize { get; private set; }
    public string FileHash { get; private set; } = string.Empty;
    public byte[] BinaryData { get; private set; } = [];
    public int TotalRecords { get; private set; }
    public int ValidRecords { get; private set; }
    public int InvalidRecords { get; private set; }
    public TrainingDatasetStatus Status { get; private set; } = TrainingDatasetStatus.Uploaded;
    public Guid UploadedByUserId { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; } = DateTimeOffset.UtcNow;
    public ICollection<TrainingExample> Examples { get; private set; } = new List<TrainingExample>();
    private TrainingDataset() { }
    public static TrainingDataset Create(string name, TrainingDatasetFormat format, string fileName, string contentType, byte[] data, string hash, Guid userId) => new() { Name = name.Trim(), Format = format, OriginalFileName = fileName, ContentType = contentType, FileSize = data.LongLength, BinaryData = data, FileHash = hash.ToLowerInvariant(), UploadedByUserId = userId };
    public void SetDescription(string? description) => Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    public void SetValidation(int total, int valid, int invalid) { TotalRecords = total; ValidRecords = valid; InvalidRecords = invalid; Status = invalid == 0 ? TrainingDatasetStatus.Ready : TrainingDatasetStatus.Invalid; }
}
