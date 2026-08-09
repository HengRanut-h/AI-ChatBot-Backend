namespace AiChatbot.Application.Abstractions.Training;
public sealed record TrainingRuntimeRequest(Guid JobId, Guid ModelId, string DatasetFileName, byte[] DatasetData, string ConfigurationJson);
public sealed record TrainingRuntimeResult(bool Succeeded, string? OutputModelPath, string MetricsJson, string? Error);
public interface ITrainingRuntime
{
    Task<TrainingRuntimeResult> RunAsync(TrainingRuntimeRequest request, CancellationToken cancellationToken);
}
