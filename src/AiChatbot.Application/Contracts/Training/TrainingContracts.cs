namespace AiChatbot.Application.Contracts.Training;
public sealed record CreateTrainingJobRequest(Guid ModelId, Guid TrainingDatasetId, string ConfigurationJson);
public sealed record TrainingJobResponse(Guid Id, Guid ModelId, Guid TrainingDatasetId, string Status, decimal ProgressPercentage, string? CurrentStep, DateTimeOffset CreatedAtUtc, string? FailureReason);
