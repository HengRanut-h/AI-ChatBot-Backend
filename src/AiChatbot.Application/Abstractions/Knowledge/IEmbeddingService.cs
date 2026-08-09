namespace AiChatbot.Application.Abstractions.Knowledge;
public interface IEmbeddingService
{
    Task<float[]> GenerateAsync(string text, CancellationToken cancellationToken);
    double CosineSimilarity(ReadOnlySpan<float> left, ReadOnlySpan<float> right);
}
