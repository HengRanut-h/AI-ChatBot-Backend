using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace AiChatbot.Api.Services;

public sealed class LocalAiChatService(
    HttpClient httpClient,
    IConfiguration configuration,
    ILogger<LocalAiChatService> logger
) : IChatModelService
{
    private readonly string _model =
        configuration["AiModel:Model"]
        ?? throw new InvalidOperationException(
            "AiModel:Model is missing from appsettings.json."
        );

    public async Task<string> GenerateReplyAsync(
        string message,
        CancellationToken cancellationToken = default
    )
    {
        var request = new LlamaChatRequest
        {
            Model = _model,
            Temperature = 0.7,
            MaxTokens = 800,
            Stream = false,

            Messages =
            [
                new LlamaChatMessage
                {
                    Role = "system",
                    Content = """
                        You are a helpful programming teacher.

                        Follow these rules:
                        - Explain concepts step by step.
                        - Use simple English.
                        - Use Khmer for difficult explanations.
                        - Give practical programming examples.
                        - Keep technical terms and source code in English.
                        - Do not invent information.
                        """
                },

                new LlamaChatMessage
                {
                    Role = "user",
                    Content = message
                }
            ]
        };

        using HttpResponseMessage response =
            await httpClient.PostAsJsonAsync(
                "v1/chat/completions",
                request,
                cancellationToken
            );

        if (!response.IsSuccessStatusCode)
        {
            string errorContent =
                await response.Content.ReadAsStringAsync(
                    cancellationToken
                );

            logger.LogError(
                "llama-server returned status {StatusCode}. Response: {Error}",
                response.StatusCode,
                errorContent
            );

            throw new HttpRequestException(
                $"llama-server returned HTTP {(int)response.StatusCode}."
            );
        }

        LlamaChatResponse? result =
            await response.Content.ReadFromJsonAsync<LlamaChatResponse>(
                cancellationToken: cancellationToken
            );

        string? reply = result?
            .Choices
            .FirstOrDefault()?
            .Message
            .Content;

        if (string.IsNullOrWhiteSpace(reply))
        {
            throw new InvalidOperationException(
                "The local AI model returned an empty response."
            );
        }

        return reply.Trim();
    }

    private sealed class LlamaChatRequest
    {
        [JsonPropertyName("model")]
        public string Model { get; set; } = string.Empty;

        [JsonPropertyName("messages")]
        public List<LlamaChatMessage> Messages { get; set; } = [];

        [JsonPropertyName("temperature")]
        public double Temperature { get; set; }

        [JsonPropertyName("max_tokens")]
        public int MaxTokens { get; set; }

        [JsonPropertyName("stream")]
        public bool Stream { get; set; }
    }

    private sealed class LlamaChatMessage
    {
        [JsonPropertyName("role")]
        public string Role { get; set; } = string.Empty;

        [JsonPropertyName("content")]
        public string Content { get; set; } = string.Empty;
    }

    private sealed class LlamaChatResponse
    {
        [JsonPropertyName("choices")]
        public List<LlamaChatChoice> Choices { get; set; } = [];
    }

    private sealed class LlamaChatChoice
    {
        [JsonPropertyName("message")]
        public LlamaChatMessage Message { get; set; } = new();
    }
}