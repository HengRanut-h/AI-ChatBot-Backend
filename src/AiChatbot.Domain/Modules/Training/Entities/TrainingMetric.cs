using AiChatbot.Domain.Common.Entities;

namespace AiChatbot.Domain.Modules.Training.Entities;

public sealed class TrainingMetric : BaseEntity
{
    public Guid TrainingJobId { get; private set; }
    public TrainingJob TrainingJob { get; private set; } = null!;
    public int Step { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public decimal Value { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; } = DateTimeOffset.UtcNow;
    private TrainingMetric() { }
    public static TrainingMetric Create(Guid jobId, int step, string name, decimal value) => new() { TrainingJobId = jobId, Step = step, Name = name.Trim(), Value = value };
}
