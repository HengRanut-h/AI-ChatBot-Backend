using System.Security.Cryptography;
using System.Text;
using AiChatbot.Application.Abstractions.Knowledge;

namespace AiChatbot.Infrastructure.Knowledge;

public sealed class SimpleEmbeddingService : IEmbeddingService
{
    private const int Dimensions = 256;

    public Task<float[]> GenerateAsync(string text, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var vector = new float[Dimensions];
        foreach (var token in Tokenize(text))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(token));
            var bucket = (int)(BitConverter.ToUInt32(hash, 0) % Dimensions);
            var sign = (hash[4] & 1) == 0 ? 1f : -1f;
            vector[bucket] += sign;
        }

        Normalize(vector);
        return Task.FromResult(vector);
    }

    public double CosineSimilarity(ReadOnlySpan<float> left, ReadOnlySpan<float> right)
    {
        if (left.Length != right.Length || left.Length == 0)
            return 0;

        double dotProduct = 0;
        double leftLength = 0;
        double rightLength = 0;

        for (var index = 0; index < left.Length; index++)
        {
            dotProduct += left[index] * right[index];
            leftLength += left[index] * left[index];
            rightLength += right[index] * right[index];
        }

        return leftLength == 0 || rightLength == 0
            ? 0
            : dotProduct / (Math.Sqrt(leftLength) * Math.Sqrt(rightLength));
    }

    private static IEnumerable<string> Tokenize(string text) =>
        text.ToLowerInvariant().Split(
            new[]
            {
                ' ', '\r', '\n', '\t', '.', ',', ';', ':', '!', '?',
                '(', ')', '[', ']', '{', '}', '"', '\''
            },
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static void Normalize(float[] vector)
    {
        var norm = Math.Sqrt(vector.Sum(value => value * value));
        if (norm <= 0)
            return;

        for (var index = 0; index < vector.Length; index++)
            vector[index] = (float)(vector[index] / norm);
    }
}
