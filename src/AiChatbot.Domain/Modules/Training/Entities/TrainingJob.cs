using AiChatbot.Domain.Common.Entities;
using AiChatbot.Domain.Modules.Training.Enums;

namespace AiChatbot.Domain.Modules.Training.Entities;

public sealed class TrainingJob : BaseEntity
{
    public Guid ModelId { get; private set; }
    public Guid? ModelVersionId { get; private set; }
    public Guid TrainingDatasetId { get; private set; }
    public TrainingDataset TrainingDataset { get; private set; } = null!;
    public Guid RequestedByUserId { get; private set; }
    public TrainingJobStatus Status { get; private set; } = TrainingJobStatus.Pending;
    public decimal ProgressPercentage { get; private set; }
    public string? CurrentStep { get; private set; }
    public int? TotalSteps { get; private set; }
    public DateTimeOffset? StartedAtUtc { get; private set; }
    public DateTimeOffset? CompletedAtUtc { get; private set; }
    public DateTimeOffset? CancelledAtUtc { get; private set; }
    public string? FailureReason { get; private set; }
    public string ConfigurationJson { get; private set; } = "{}";
    public string MetricsJson { get; private set; } = "{}";
    public DateTimeOffset CreatedAtUtc { get; private set; } = DateTimeOffset.UtcNow;
    public ICollection<TrainingMetric> Metrics { get; private set; } = new List<TrainingMetric>();
    private TrainingJob() { }
    public static TrainingJob Create(Guid modelId, Guid datasetId, Guid requestedBy, string configurationJson) => new() { ModelId = modelId, TrainingDatasetId = datasetId, RequestedByUserId = requestedBy, ConfigurationJson = string.IsNullOrWhiteSpace(configurationJson) ? "{}" : configurationJson };
    public void Start() { Status = TrainingJobStatus.Training; StartedAtUtc ??= DateTimeOffset.UtcNow; CurrentStep = "Training"; }
    public void UpdateProgress(decimal progress, string? step = null) { ProgressPercentage = Math.Clamp(progress, 0, 100); CurrentStep = step ?? CurrentStep; }
    public void Complete(Guid versionId, string metricsJson) { ModelVersionId = versionId; MetricsJson = metricsJson; ProgressPercentage = 100; Status = TrainingJobStatus.Completed; CompletedAtUtc = DateTimeOffset.UtcNow; }
    public void Fail(string reason) { FailureReason = reason; Status = TrainingJobStatus.Failed; CompletedAtUtc = DateTimeOffset.UtcNow; }
    public void Cancel() { Status = TrainingJobStatus.Cancelled; CancelledAtUtc = DateTimeOffset.UtcNow; }
    public void Retry() { Status = TrainingJobStatus.Pending; ProgressPercentage = 0; FailureReason = null; StartedAtUtc = null; CompletedAtUtc = null; CancelledAtUtc = null; CurrentStep = null; }
}
