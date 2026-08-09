namespace AiChatbot.Application.Abstractions.Ai;

public sealed record ChatMessageInput(string Role, string Content);
public sealed record ChatCompletionRequest(string Provider, string Model, decimal Temperature, int MaximumOutputTokens, IReadOnlyList<ChatMessageInput> Messages);
public sealed record ChatCompletionResult(string Content, string Model, int PromptTokens, int CompletionTokens, long ProcessingDurationMs);
public sealed record ChatStreamChunk(int Index, string Content, bool IsFinal = false);

public interface IChatModelService
{
    Task<ChatCompletionResult> GenerateAsync(ChatCompletionRequest request, CancellationToken cancellationToken);
    IAsyncEnumerable<ChatStreamChunk> GenerateStreamAsync(ChatCompletionRequest request, CancellationToken cancellationToken);
}
