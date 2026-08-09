using AiChatbot.Domain.Common.Entities;

namespace AiChatbot.Domain.Modules.Training.Entities;

public sealed class TrainingExample : BaseEntity
{
    public Guid TrainingDatasetId { get; private set; }
    public TrainingDataset TrainingDataset { get; private set; } = null!;
    public string Instruction { get; private set; } = string.Empty;
    public string? Input { get; private set; }
    public string ExpectedOutput { get; private set; } = string.Empty;
    public string? MetadataJson { get; private set; }
    public string ValidationStatus { get; private set; } = "Valid";
    public string? ValidationErrors { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; } = DateTimeOffset.UtcNow;
    private TrainingExample() { }
    public static TrainingExample Create(Guid datasetId, string instruction, string? input, string expectedOutput, string? metadataJson = null, string validationStatus = "Valid", string? validationErrors = null) => new() { TrainingDatasetId = datasetId, Instruction = instruction, Input = input, ExpectedOutput = expectedOutput, MetadataJson = metadataJson, ValidationStatus = validationStatus, ValidationErrors = validationErrors };
}
