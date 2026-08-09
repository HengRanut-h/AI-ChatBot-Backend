namespace AiChatbot.Application.Contracts.Ai;
public sealed record GenerateAiRequest(Guid? ConversationId, string Provider, string Model, decimal Temperature, int MaximumOutputTokens, IReadOnlyList<GenerateAiMessage> Messages, Guid? KnowledgeBaseId = null);
public sealed record GenerateAiMessage(string Role, string Content);
public sealed record RagSource(Guid DocumentId, Guid ChunkId, string DocumentTitle, string Content, double Score);
public sealed record GenerateAiResponse(string Content, string Model, int PromptTokens, int CompletionTokens, long ProcessingDurationMs, IReadOnlyList<RagSource> Sources);
