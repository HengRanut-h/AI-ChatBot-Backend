using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;

using AiChatbot.Application.Abstractions.Ai;
using AiChatbot.Application.Common.Exceptions;

using Microsoft.Extensions.Configuration;

namespace AiChatbot.Infrastructure.Ai;

public sealed class ChatModelService(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration)
    : IChatModelService
{
    // =========================================================
    // NON-STREAMING GENERATION
    // =========================================================

    public async Task<ChatCompletionResult> GenerateAsync(
        ChatCompletionRequest request,
        CancellationToken cancellationToken)
    {
        Validate(request);

        // =====================================================
        // MOCK PROVIDER
        // =====================================================

        if (IsMockProvider(request.Provider))
        {
            return await GenerateMockAsync(
                request,
                cancellationToken);
        }

        // =====================================================
        // REAL MODEL PROVIDER
        // =====================================================

        var stopwatch =
            Stopwatch.StartNew();

        var client =
            CreateClient(
                request.Provider,
                request.Model);

        var runtimeModel =
            ResolveRuntimeModel(
                request.Provider,
                request.Model);

        var payload = new
        {
            model =
                runtimeModel,

            temperature =
                request.Temperature,

            max_tokens =
                request.MaximumOutputTokens,

            stream =
                false,

            messages =
                request.Messages
                    .Select(
                        message => new
                        {
                            role =
                                message.Role,

                            content =
                                message.Content
                        })
                    .ToArray()
        };

        using var response =
            await client.PostAsJsonAsync(
                "v1/chat/completions",
                payload,
                cancellationToken);

        var body =
            await response.Content
                .ReadAsStringAsync(
                    cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new ModelGenerationException(
                BuildProviderErrorMessage(
                    request.Provider,
                    request.Model,
                    response.StatusCode,
                    body));
        }

        try
        {
            using var json =
                JsonDocument.Parse(
                    body);

            var content =
                ExtractCompletionContent(
                    json.RootElement);

            var promptTokens =
                TryGetUsage(
                    json.RootElement,
                    "prompt_tokens")
                ??
                CountTokens(
                    request.Messages
                        .Select(
                            message =>
                                message.Content));

            var completionTokens =
                TryGetUsage(
                    json.RootElement,
                    "completion_tokens")
                ??
                CountTokens(
                    [content]);

            stopwatch.Stop();

            return new ChatCompletionResult(
                content,
                request.Model,
                promptTokens,
                completionTokens,
                stopwatch.ElapsedMilliseconds);
        }
        catch (JsonException exception)
        {
            throw new ModelGenerationException(
                $"The AI provider returned invalid JSON for model '{request.Model}'.",
                exception);
        }
        catch (KeyNotFoundException exception)
        {
            throw new ModelGenerationException(
                $"The AI provider response did not contain the expected completion data for model '{request.Model}'.",
                exception);
        }
    }

    // =========================================================
    // STREAMING GENERATION
    // =========================================================

    public async IAsyncEnumerable<ChatStreamChunk>
        GenerateStreamAsync(
            ChatCompletionRequest request,
            [EnumeratorCancellation]
            CancellationToken cancellationToken)
    {
        Validate(request);

        // =====================================================
        // MOCK PROVIDER
        // =====================================================

        if (IsMockProvider(
                request.Provider))
        {
            await foreach (
                var chunk in GenerateMockStreamAsync(
                    request,
                    cancellationToken))
            {
                yield return chunk;
            }

            yield break;
        }

        // =====================================================
        // REAL MODEL PROVIDER
        // =====================================================

        var client =
            CreateClient(
                request.Provider,
                request.Model);

        var runtimeModel =
            ResolveRuntimeModel(
                request.Provider,
                request.Model);

        var payload =
            JsonSerializer.Serialize(
                new
                {
                    model =
                        runtimeModel,

                    temperature =
                        request.Temperature,

                    max_tokens =
                        request.MaximumOutputTokens,

                    stream =
                        true,

                    messages =
                        request.Messages
                            .Select(
                                message => new
                                {
                                    role =
                                        message.Role,

                                    content =
                                        message.Content
                                })
                            .ToArray()
                });

        using var message =
            new HttpRequestMessage(
                HttpMethod.Post,
                "v1/chat/completions")
            {
                Content =
                    new StringContent(
                        payload,
                        Encoding.UTF8,
                        "application/json")
            };

        message.Headers.Accept.Add(
            new MediaTypeWithQualityHeaderValue(
                "text/event-stream"));

        using var response =
            await client.SendAsync(
                message,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody =
                await response.Content
                    .ReadAsStringAsync(
                        cancellationToken);

            throw new ModelGenerationException(
                BuildProviderErrorMessage(
                    request.Provider,
                    request.Model,
                    response.StatusCode,
                    errorBody));
        }

        await using var stream =
            await response.Content
                .ReadAsStreamAsync(
                    cancellationToken);

        using var reader =
            new StreamReader(
                stream);

        var index = 0;

        while (!reader.EndOfStream)
        {
            cancellationToken
                .ThrowIfCancellationRequested();

            var line =
                await reader.ReadLineAsync(
                    cancellationToken);

            if (string.IsNullOrWhiteSpace(
                    line))
            {
                continue;
            }

            if (!line.StartsWith(
                    "data:",
                    StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var data =
                line[5..]
                    .Trim();

            if (string.IsNullOrWhiteSpace(
                    data))
            {
                continue;
            }

            if (data.Equals(
                    "[DONE]",
                    StringComparison.OrdinalIgnoreCase))
            {
                break;
            }

            var content =
                TryExtractStreamContent(
                    data);

            if (string.IsNullOrEmpty(
                    content))
            {
                continue;
            }

            yield return
                new ChatStreamChunk(
                    index++,
                    content);
        }

        yield return
            new ChatStreamChunk(
                index,
                string.Empty,
                true);
    }

    // =========================================================
    // MOCK GENERATION
    // =========================================================

    private static Task<ChatCompletionResult>
        GenerateMockAsync(
            ChatCompletionRequest request,
            CancellationToken cancellationToken)
    {
        cancellationToken
            .ThrowIfCancellationRequested();

        var question =
            request.Messages
                .LastOrDefault(
                    message =>
                        message.Role.Equals(
                            "user",
                            StringComparison.OrdinalIgnoreCase))
                ?.Content
            ??
            string.Empty;

        var answer =
            $"Mock AI response: You asked \"{question}\"";

        var promptTokens =
            CountTokens(
                request.Messages
                    .Select(
                        message =>
                            message.Content));

        var completionTokens =
            CountTokens(
                [answer]);

        var result =
            new ChatCompletionResult(
                answer,
                request.Model,
                promptTokens,
                completionTokens,
                1);

        return Task.FromResult(
            result);
    }

    // =========================================================
    // MOCK STREAM
    // =========================================================

    private async IAsyncEnumerable<ChatStreamChunk>
        GenerateMockStreamAsync(
            ChatCompletionRequest request,
            [EnumeratorCancellation]
            CancellationToken cancellationToken)
    {
        var result =
            await GenerateMockAsync(
                request,
                cancellationToken);

        var words =
            result.Content.Split(
                ' ',
                StringSplitOptions.RemoveEmptyEntries);

        for (
            var index = 0;
            index < words.Length;
            index++)
        {
            cancellationToken
                .ThrowIfCancellationRequested();

            var content =
                (index == 0
                    ? string.Empty
                    : " ")
                +
                words[index];

            var isCompleted =
                index ==
                words.Length - 1;

            yield return
                new ChatStreamChunk(
                    index,
                    content,
                    isCompleted);

            await Task.Delay(
                35,
                cancellationToken);
        }
    }

    // =========================================================
    // CREATE HTTP CLIENT
    // =========================================================

    private HttpClient CreateClient(
        string provider,
        string model)
    {
        var client =
            httpClientFactory
                .CreateClient(
                    "ai-local");

        var baseUrl =
            ResolveBaseUrl(
                provider,
                model);

        client.BaseAddress =
            new Uri(
                EnsureTrailingSlash(
                    baseUrl));

        client.DefaultRequestHeaders
            .Authorization =
            null;

        var apiKey =
            ResolveApiKey(
                provider,
                model);

        if (!string.IsNullOrWhiteSpace(
                apiKey))
        {
            client.DefaultRequestHeaders
                .Authorization =
                new AuthenticationHeaderValue(
                    "Bearer",
                    apiKey);
        }

        return client;
    }

    // =========================================================
    // RESOLVE BASE URL
    // =========================================================

    private string ResolveBaseUrl(
        string provider,
        string model)
    {
        return
            configuration[
                $"AiProviders:{provider}:Models:{model}:BaseUrl"]
            ??
            configuration[
                $"AiModels:{model}:BaseUrl"]
            ??
            configuration[
                $"AiProviders:{provider}:BaseUrl"]
            ??
            configuration[
                "AiProviders:Local:BaseUrl"]
            ??
            "http://127.0.0.1:8081/";
    }

    // =========================================================
    // RESOLVE API KEY
    // =========================================================

    private string? ResolveApiKey(
        string provider,
        string model)
    {
        return
            configuration[
                $"AiProviders:{provider}:Models:{model}:ApiKey"]
            ??
            configuration[
                $"AiModels:{model}:ApiKey"]
            ??
            configuration[
                $"AiProviders:{provider}:ApiKey"]
            ??
            configuration[
                "AiProviders:Local:ApiKey"];
    }

    // =========================================================
    // RESOLVE RUNTIME MODEL
    // =========================================================

    private string ResolveRuntimeModel(
        string provider,
        string model)
    {
        return
            configuration[
                $"AiProviders:{provider}:Models:{model}:RuntimeModel"]
            ??
            configuration[
                $"AiModels:{model}:RuntimeModel"]
            ??
            model;
    }

    // =========================================================
    // COMPLETION CONTENT
    // =========================================================

    private static string ExtractCompletionContent(
        JsonElement root)
    {
        if (!root.TryGetProperty(
                "choices",
                out var choices))
        {
            throw new KeyNotFoundException(
                "Response does not contain 'choices'.");
        }

        if (
            choices.ValueKind !=
                JsonValueKind.Array
            ||
            choices.GetArrayLength() == 0)
        {
            throw new KeyNotFoundException(
                "Response contains no completion choices.");
        }

        var choice =
            choices[0];

        if (!choice.TryGetProperty(
                "message",
                out var message))
        {
            throw new KeyNotFoundException(
                "Response choice does not contain 'message'.");
        }

        if (!message.TryGetProperty(
                "content",
                out var contentElement))
        {
            return string.Empty;
        }

        return ExtractTextContent(
            contentElement);
    }

    // =========================================================
    // STREAM CONTENT
    // =========================================================

    private static string?
        TryExtractStreamContent(
            string data)
    {
        try
        {
            using var json =
                JsonDocument.Parse(
                    data);

            if (!json.RootElement
                    .TryGetProperty(
                        "choices",
                        out var choices))
            {
                return null;
            }

            if (
                choices.ValueKind !=
                    JsonValueKind.Array
                ||
                choices.GetArrayLength() == 0)
            {
                return null;
            }

            var choice =
                choices[0];

            if (!choice.TryGetProperty(
                    "delta",
                    out var delta))
            {
                return null;
            }

            if (!delta.TryGetProperty(
                    "content",
                    out var contentElement))
            {
                return null;
            }

            return ExtractTextContent(
                contentElement);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // =========================================================
    // CONTENT FORMAT SUPPORT
    // =========================================================

    private static string ExtractTextContent(
        JsonElement contentElement)
    {
        if (
            contentElement.ValueKind ==
            JsonValueKind.String)
        {
            return contentElement
                       .GetString()
                   ??
                   string.Empty;
        }

        if (
            contentElement.ValueKind ==
            JsonValueKind.Null)
        {
            return string.Empty;
        }

        if (
            contentElement.ValueKind ==
            JsonValueKind.Array)
        {
            var builder =
                new StringBuilder();

            foreach (
                var part in
                contentElement
                    .EnumerateArray())
            {
                if (
                    part.ValueKind ==
                    JsonValueKind.String)
                {
                    builder.Append(
                        part.GetString());

                    continue;
                }

                if (
                    part.ValueKind !=
                    JsonValueKind.Object)
                {
                    continue;
                }

                if (
                    part.TryGetProperty(
                        "text",
                        out var text)
                    &&
                    text.ValueKind ==
                        JsonValueKind.String)
                {
                    builder.Append(
                        text.GetString());
                }
            }

            return builder
                .ToString();
        }

        return string.Empty;
    }

    // =========================================================
    // VALIDATION
    // =========================================================

    private static void Validate(
        ChatCompletionRequest request)
    {
        ArgumentNullException
            .ThrowIfNull(
                request);

        if (
            request.Messages is null
            ||
            request.Messages.Count == 0)
        {
            throw new ArgumentException(
                "At least one chat message is required.");
        }

        if (
            string.IsNullOrWhiteSpace(
                request.Provider))
        {
            throw new ArgumentException(
                "Provider is required.");
        }

        if (
            string.IsNullOrWhiteSpace(
                request.Model))
        {
            throw new ArgumentException(
                "Model is required.");
        }

        if (
            request.MaximumOutputTokens <= 0)
        {
            throw new ArgumentException(
                "Maximum output tokens must be greater than zero.");
        }

        if (
            request.Temperature < 0)
        {
            throw new ArgumentException(
                "Temperature cannot be negative.");
        }
    }

    // =========================================================
    // MOCK PROVIDER
    // =========================================================

    private static bool IsMockProvider(
        string provider)
    {
        return provider.Equals(
            "mock",
            StringComparison.OrdinalIgnoreCase);
    }

    // =========================================================
    // PROVIDER ERROR
    // =========================================================

    private static string
        BuildProviderErrorMessage(
            string provider,
            string model,
            System.Net.HttpStatusCode statusCode,
            string body)
    {
        var safeBody =
            string.IsNullOrWhiteSpace(
                body)
                ? "No response body."
                : body.Length > 2000
                    ? body[..2000]
                    : body;

        return
            $"AI provider '{provider}' returned " +
            $"{(int)statusCode} for model '{model}'. " +
            $"Response: {safeBody}";
    }

    // =========================================================
    // TRAILING SLASH
    // =========================================================

    private static string EnsureTrailingSlash(
        string value)
    {
        return value.EndsWith(
            "/",
            StringComparison.Ordinal)
            ? value
            : value + "/";
    }

    // =========================================================
    // APPROXIMATE TOKEN COUNT
    // =========================================================

    private static int CountTokens(
        IEnumerable<string> texts)
    {
        return texts.Sum(
            text =>
            {
                if (
                    string.IsNullOrWhiteSpace(
                        text))
                {
                    return 0;
                }

                return Math.Max(
                    1,
                    text.Split(
                            (char[]?)null,
                            StringSplitOptions
                                .RemoveEmptyEntries)
                        .Length);
            });
    }

    // =========================================================
    // TOKEN USAGE
    // =========================================================

    private static int? TryGetUsage(
        JsonElement root,
        string property)
    {
        if (!root.TryGetProperty(
                "usage",
                out var usage))
        {
            return null;
        }

        if (!usage.TryGetProperty(
                property,
                out var value))
        {
            return null;
        }

        return value.TryGetInt32(
            out var result)
            ? result
            : null;
    }
}