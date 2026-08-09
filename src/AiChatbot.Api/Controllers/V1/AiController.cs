using AiChatbot.Api.Extensions;
using AiChatbot.Api.Services;

using AiChatbot.Application.Abstractions.Ai;
using AiChatbot.Application.Abstractions.Knowledge;
using AiChatbot.Application.Common.Exceptions;
using AiChatbot.Application.Common.Models;
using AiChatbot.Application.Contracts.Ai;

using AiChatbot.Domain.Modules.Administration.Entities;
using AiChatbot.Domain.Modules.Conversations.Entities;
using AiChatbot.Domain.Modules.Conversations.Enums;

using AiChatbot.Persistence;

using Asp.Versioning;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AiChatbot.Api.Controllers.V1;

[ApiVersion(1.0)]
[Authorize]
[Route("api/v{version:apiVersion}/ai")]
public sealed class AiController(
    ApplicationDbContext db,
    IChatModelService chat,
    IKnowledgeSearchService knowledge,
    FeatureGate features)
    : ApiControllerBase
{
    // =========================================================
    // GENERATE
    // =========================================================

    [HttpPost("generate")]
    public async Task<ActionResult<ApiResponse<object>>> Generate(
        [FromBody] GenerateAiRequest request,
        CancellationToken cancellationToken)
    {
        // =====================================================
        // 0. VALIDATE REQUEST
        // =====================================================

        ValidateRequest(request);

        var userId =
            User.GetUserId();

        // =====================================================
        // 1. VALIDATE MODEL
        // =====================================================

        var model = await db.AiModels
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x =>
                    x.Slug == request.Model &&
                    x.IsActive,
                cancellationToken)
            ?? throw new ModelNotAvailableException(
                "Selected AI model is not active or does not exist.");

        // =====================================================
        // VALIDATE PROVIDER
        // =====================================================

        if (!model.Provider
                .ToString()
                .Equals(
                    request.Provider,
                    StringComparison.OrdinalIgnoreCase))
        {
            throw new ModelNotAvailableException(
                "Requested provider does not match the selected model.");
        }

        // =====================================================
        // 2. GET LATEST USER MESSAGE
        // =====================================================

        var latestUserContent =
            GetLatestUserContent(
                request);

        // =====================================================
        // 3. LOAD CONVERSATION
        // =====================================================

        Conversation? conversation = null;

        Message? userMessage = null;

        var knowledgeBaseId =
            request.KnowledgeBaseId;

        if (request.ConversationId.HasValue)
        {
            conversation =
                await db.Conversations
                    .FirstOrDefaultAsync(
                        x =>
                            x.Id ==
                            request.ConversationId.Value &&
                            x.UserId == userId,
                        cancellationToken)
                ?? throw new NotFoundException(
                    "Conversation was not found.");

            // -------------------------------------------------
            // If request does not specify a knowledge base,
            // use the knowledge base assigned to conversation.
            // -------------------------------------------------

            knowledgeBaseId ??=
                conversation.KnowledgeBaseId;

            // =================================================
            // 4. SAVE USER MESSAGE
            // =================================================

            if (!string.IsNullOrWhiteSpace(
                    latestUserContent))
            {
                userMessage =
                    Message.Create(
                        conversation.Id,
                        userId,
                        MessageRole.User,
                        latestUserContent,
                        model.Id);

                userMessage.Complete(
                    latestUserContent);

                db.Messages.Add(
                    userMessage);

                // FIX:
                // Use positional parameters because
                // RecordMessage does not contain parameters named
                // promptTokens / completionTokens.

                conversation.RecordMessage(
                    0,
                    0);
            }
        }

        // =====================================================
        // 5. KNOWLEDGE BASE / RAG
        // =====================================================

        IReadOnlyList<KnowledgeSearchResult> sources =
            [];

        if (knowledgeBaseId.HasValue)
        {
            // -------------------------------------------------
            // Check feature flag
            // -------------------------------------------------

            await features.EnsureEnabledAsync(
                "AllowDocumentChat",
                cancellationToken);

            // -------------------------------------------------
            // Search relevant document chunks
            // -------------------------------------------------

            if (!string.IsNullOrWhiteSpace(
                    latestUserContent))
            {
                // FIX:
                // SearchAsync does not contain named
                // parameters "limit" and "minimumScore".
                // Use positional arguments.

                sources =
                    await knowledge.SearchAsync(
                        knowledgeBaseId.Value,
                        latestUserContent,
                        5,
                        0.1,
                        cancellationToken);
            }
        }

        // =====================================================
        // 6. BUILD AI INPUT
        // =====================================================

        var input =
            request.Messages
                .Select(
                    x =>
                        new ChatMessageInput(
                            x.Role,
                            x.Content))
                .ToList();

        // =====================================================
        // ADD KNOWLEDGE BASE CONTEXT
        // =====================================================

        if (sources.Count > 0)
        {
            var context =
                BuildKnowledgeContext(
                    sources);

            input.Insert(
                0,
                new ChatMessageInput(
                    "system",
                    context));
        }

        // =====================================================
        // 7. GENERATE AI RESPONSE
        // =====================================================

        ChatCompletionResult result;

        try
        {
            result =
                await chat.GenerateAsync(
                    new ChatCompletionRequest(
                        request.Provider,
                        request.Model,
                        request.Temperature,
                        request.MaximumOutputTokens,
                        input),
                    cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException(
                "AI generation failed.",
                exception);
        }

        // =====================================================
        // 8. SAVE ASSISTANT MESSAGE
        // =====================================================

        Message? assistantMessage = null;

        if (conversation is not null)
        {
            assistantMessage =
                Message.Create(
                    conversation.Id,
                    userId: null,
                    MessageRole.Assistant,
                    content: string.Empty,
                    modelId: model.Id,
                    parentMessageId:
                        userMessage?.Id);

            assistantMessage.Complete(
                result.Content,
                result.PromptTokens,
                result.CompletionTokens,
                result.ProcessingDurationMs);

            db.Messages.Add(
                assistantMessage);

            // This usage is already correct.

            conversation.RecordMessage(
                result.PromptTokens,
                result.CompletionTokens);
        }

        // =====================================================
        // 9. USAGE LOG
        // =====================================================

        var usageLog =
            UsageLog.Create(
                userId,
                conversation?.Id,
                assistantMessage?.Id,
                model.Id,
                request.Provider,
                result.PromptTokens,
                result.CompletionTokens,
                result.ProcessingDurationMs,
                succeeded: true);

        db.UsageLogs.Add(
            usageLog);

        // =====================================================
        // 10. SAVE DATABASE
        // =====================================================

        await db.SaveChangesAsync(
            cancellationToken);

        // =====================================================
        // 11. BUILD RAG SOURCE RESPONSE
        // =====================================================

        var responseSources =
            sources
                .Select(
                    x =>
                        new RagSource(
                            x.DocumentId,
                            x.ChunkId,
                            x.DocumentTitle,
                            x.Content,
                            x.Score))
                .ToList();

        // =====================================================
        // 12. BUILD RESPONSE
        // =====================================================

        var response =
            new GenerateAiResponse(
                result.Content,
                result.Model,
                result.PromptTokens,
                result.CompletionTokens,
                result.ProcessingDurationMs,
                responseSources);

        return Success<object>(
            response,
            "AI response generated successfully.");
    }

    // =========================================================
    // BUILD KNOWLEDGE CONTEXT
    // =========================================================

    private static string BuildKnowledgeContext(
        IReadOnlyCollection<KnowledgeSearchResult> sources)
    {
        return
            "Use the following knowledge-base context when it is relevant. " +
            "If the context does not contain the answer, say so.\n\n" +
            string.Join(
                "\n\n---\n\n",
                sources.Select(
                    (source, index) =>
                        $"Source {index + 1}: " +
                        $"{source.DocumentTitle}\n" +
                        source.Content));
    }

    // =========================================================
    // GET LATEST USER CONTENT
    // =========================================================

    private static string? GetLatestUserContent(
        GenerateAiRequest request)
    {
        return request.Messages
            .LastOrDefault(
                x =>
                    x.Role.Equals(
                        "user",
                        StringComparison.OrdinalIgnoreCase))
            ?.Content
            ?.Trim();
    }

    // =========================================================
    // VALIDATE REQUEST
    // =========================================================

    private static void ValidateRequest(
        GenerateAiRequest request)
    {
        // -----------------------------------------------------
        // Provider
        // -----------------------------------------------------

        if (string.IsNullOrWhiteSpace(
                request.Provider))
        {
            throw new ArgumentException(
                "Provider is required.",
                nameof(request.Provider));
        }

        // -----------------------------------------------------
        // Model
        // -----------------------------------------------------

        if (string.IsNullOrWhiteSpace(
                request.Model))
        {
            throw new ArgumentException(
                "Model is required.",
                nameof(request.Model));
        }

        // -----------------------------------------------------
        // Messages
        // -----------------------------------------------------

        if (request.Messages is null ||
            request.Messages.Count == 0)
        {
            throw new ArgumentException(
                "At least one message is required.",
                nameof(request.Messages));
        }

        // -----------------------------------------------------
        // Temperature
        // -----------------------------------------------------

        if (request.Temperature
            is < 0 or > 2)
        {
            throw new ArgumentOutOfRangeException(
                nameof(request.Temperature),
                "Temperature must be between 0 and 2.");
        }

        // -----------------------------------------------------
        // Maximum output tokens
        // -----------------------------------------------------

        if (request.MaximumOutputTokens
            is < 1 or > 8192)
        {
            throw new ArgumentOutOfRangeException(
                nameof(request.MaximumOutputTokens),
                "Maximum output tokens must be between 1 and 8192.");
        }

        // -----------------------------------------------------
        // Validate every message
        // -----------------------------------------------------

        foreach (var message in request.Messages)
        {
            if (string.IsNullOrWhiteSpace(
                    message.Role))
            {
                throw new ArgumentException(
                    "Message role is required.");
            }

            if (string.IsNullOrWhiteSpace(
                    message.Content))
            {
                throw new ArgumentException(
                    "Message content is required.");
            }
        }
    }
}