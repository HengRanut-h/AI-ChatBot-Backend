using System.Security.Cryptography;

using AiChatbot.Api.Extensions;
using AiChatbot.Api.Hubs;
using AiChatbot.Api.Services;

using AiChatbot.Application.Abstractions.Ai;
using AiChatbot.Application.Common.Exceptions;
using AiChatbot.Application.Common.Models;
using AiChatbot.Application.Contracts.Conversations;

using AiChatbot.Domain.Modules.Administration.Entities;
using AiChatbot.Domain.Modules.Administration.Enums;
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
[Route("api/v{version:apiVersion}")]
public sealed class MessagesController(
    ApplicationDbContext db,
    IConfiguration configuration,
    FeatureGate features,
    IChatModelService chat,
    GenerationCancellationRegistry cancellationRegistry)
    : ApiControllerBase
{
    // =========================================================
    // GET CONVERSATION MESSAGES
    // =========================================================

    [HttpGet("conversations/{conversationId:guid}/messages")]
    public async Task<
        ActionResult<ApiResponse<IReadOnlyList<MessageResponse>>>> GetMessages(
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        var userId =
            User.GetUserId();

        await EnsureConversationOwner(
            conversationId,
            userId,
            cancellationToken);

        var entities =
            await db.Messages
                .AsNoTracking()
                .Where(x =>
                    x.ConversationId ==
                    conversationId)
                .OrderBy(x =>
                    x.CreatedAtUtc)
                .ToListAsync(
                    cancellationToken);

        var messages =
            entities
                .Select(Map)
                .ToList();

        return Success<IReadOnlyList<MessageResponse>>(
            messages);
    }

    // =========================================================
    // CREATE MESSAGE
    // =========================================================

    [HttpPost("conversations/{conversationId:guid}/messages")]
    public async Task<ActionResult<ApiResponse<MessageResponse>>> Create(
        Guid conversationId,
        SendMessageRequest request,
        CancellationToken cancellationToken)
    {
        var userId =
            User.GetUserId();

        var conversation =
            await EnsureConversationOwner(
                conversationId,
                userId,
                cancellationToken);

        var maximumLength =
            configuration.GetValue(
                "Chat:MaximumMessageLength",
                20000);

        if (string.IsNullOrWhiteSpace(
                request.Content))
        {
            throw new ArgumentException(
                "Message content is required.",
                nameof(request.Content));
        }

        if (request.Content.Length >
            maximumLength)
        {
            throw new ArgumentException(
                $"Message content must not exceed {maximumLength} characters.",
                nameof(request.Content));
        }

        var content =
            request.Content.Trim();

        var message =
            Message.Create(
                conversationId,
                userId,
                MessageRole.User,
                content,
                request.ModelId ??
                conversation.AiModelId,
                request.ParentMessageId);

        message.Complete(
            message.Content);

        db.Messages.Add(
            message);

        conversation.RecordMessage(
            0,
            0);

        await db.SaveChangesAsync(
            cancellationToken);

        return CreatedSuccess(
            Map(message),
            "Message created successfully.");
    }

    // =========================================================
    // UPDATE MESSAGE
    // =========================================================

    [HttpPut("messages/{id:guid}")]
    public async Task<ActionResult<ApiResponse<MessageResponse>>> Update(
        Guid id,
        UpdateMessageRequest request,
        CancellationToken cancellationToken)
    {
        var userId =
            User.GetUserId();

        var message =
            await db.Messages
                .Include(x =>
                    x.Conversation)
                .FirstOrDefaultAsync(
                    x =>
                        x.Id == id &&
                        x.Conversation.UserId ==
                        userId,
                    cancellationToken)
            ?? throw new NotFoundException(
                "Message was not found.");

        if (message.Role !=
            MessageRole.User)
        {
            throw new ConflictException(
                "Only user messages can be edited.");
        }

        var maximumLength =
            configuration.GetValue(
                "Chat:MaximumMessageLength",
                20000);

        if (string.IsNullOrWhiteSpace(
                request.Content))
        {
            throw new ArgumentException(
                "Message content is required.",
                nameof(request.Content));
        }

        if (request.Content.Length >
            maximumLength)
        {
            throw new ArgumentException(
                $"Message content must not exceed {maximumLength} characters.",
                nameof(request.Content));
        }

        message.Edit(
            request.Content.Trim());

        await db.SaveChangesAsync(
            cancellationToken);

        return Success(
            Map(message),
            "Message updated successfully.");
    }

    // =========================================================
    // DELETE MESSAGE
    // =========================================================

    [HttpDelete("messages/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> Delete(
        Guid id,
        CancellationToken cancellationToken)
    {
        var userId =
            User.GetUserId();

        var message =
            await db.Messages
                .Include(x =>
                    x.Conversation)
                .FirstOrDefaultAsync(
                    x =>
                        x.Id == id &&
                        x.Conversation.UserId ==
                        userId,
                    cancellationToken)
            ?? throw new NotFoundException(
                "Message was not found.");

        message.SoftDelete(
            userId);

        await db.SaveChangesAsync(
            cancellationToken);

        return Success<object>(
            new
            {
                message.Id
            },
            "Message deleted successfully.");
    }

    // =========================================================
    // REGENERATE AI MESSAGE
    // =========================================================

    [HttpPost("messages/{id:guid}/regenerate")]
    public async Task<ActionResult<ApiResponse<MessageResponse>>> Regenerate(
        Guid id,
        CancellationToken cancellationToken)
    {
        await features.EnsureEnabledAsync(
            "AllowMessageRegeneration",
            cancellationToken);

        var userId =
            User.GetUserId();

        var original =
            await db.Messages
                .Include(x =>
                    x.Conversation)
                .FirstOrDefaultAsync(
                    x =>
                        x.Id == id &&
                        x.Conversation.UserId ==
                        userId,
                    cancellationToken)
            ?? throw new NotFoundException(
                "Message was not found.");

        if (original.Role !=
            MessageRole.Assistant)
        {
            throw new ConflictException(
                "Only assistant messages can be regenerated.");
        }

        var modelId =
            original.AiModelId ??
            original.Conversation.AiModelId
            ?? throw new ConflictException(
                "No AI model is associated with this message.");

        var model =
            await db.AiModels
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x =>
                        x.Id == modelId &&
                        x.IsActive,
                    cancellationToken)
            ?? throw new ModelNotAvailableException(
                "The message model is not available.");

        // -----------------------------------------------------
        // Load history before original assistant message
        // -----------------------------------------------------

        var history =
            await db.Messages
                .AsNoTracking()
                .Where(x =>
                    x.ConversationId ==
                    original.ConversationId &&
                    x.CreatedAtUtc <
                    original.CreatedAtUtc &&
                    x.Status ==
                    MessageStatus.Completed)
                .OrderBy(x =>
                    x.CreatedAtUtc)
                .Take(50)
                .ToListAsync(
                    cancellationToken);

        var inputs =
            history
                .Select(x =>
                    new ChatMessageInput(
                        x.Role
                            .ToString()
                            .ToLowerInvariant(),
                        x.Content))
                .ToList();

        // -----------------------------------------------------
        // Generate
        // -----------------------------------------------------

        var result =
            await chat.GenerateAsync(
                new ChatCompletionRequest(
                    model.Provider.ToString(),
                    model.Slug,
                    model.DefaultTemperature,
                    model.MaximumOutputTokens,
                    inputs),
                cancellationToken);

        // -----------------------------------------------------
        // Save regenerated response
        // -----------------------------------------------------

        var regenerated =
            Message.Create(
                original.ConversationId,
                null,
                MessageRole.Assistant,
                string.Empty,
                model.Id,
                original.ParentMessageId);

        regenerated.Complete(
            result.Content,
            result.PromptTokens,
            result.CompletionTokens,
            result.ProcessingDurationMs);

        db.Messages.Add(
            regenerated);

        original.Conversation.RecordMessage(
            result.PromptTokens,
            result.CompletionTokens);

        // -----------------------------------------------------
        // Usage log
        // -----------------------------------------------------

        db.UsageLogs.Add(
            UsageLog.Create(
                userId,
                original.ConversationId,
                regenerated.Id,
                model.Id,
                model.Provider.ToString(),
                result.PromptTokens,
                result.CompletionTokens,
                result.ProcessingDurationMs,
                true));

        await db.SaveChangesAsync(
            cancellationToken);

        return CreatedSuccess(
            Map(regenerated),
            "AI response regenerated successfully.");
    }

    // =========================================================
    // STOP GENERATION
    // =========================================================

    [HttpPost("messages/{id:guid}/stop")]
    public ActionResult<ApiResponse<object>> Stop(
        Guid id,
        [FromBody] StopRequest request)
    {
        if (string.IsNullOrWhiteSpace(
                request.OperationId))
        {
            throw new ArgumentException(
                "Operation id is required.",
                nameof(request.OperationId));
        }

        var userId =
            User.GetUserId();

        var cancelled =
            cancellationRegistry.Cancel(
                request.OperationId,
                userId);

        return Success<object>(
            new
            {
                messageId = id,
                operationId =
                    request.OperationId,
                cancelled
            },
            cancelled
                ? "Generation cancellation requested."
                : "No active generation was found.");
    }

    // =========================================================
    // MESSAGE FEEDBACK
    // =========================================================

    [HttpPost("messages/{id:guid}/feedback")]
    public async Task<ActionResult<ApiResponse<object>>> Feedback(
        Guid id,
        FeedbackRequest request,
        CancellationToken cancellationToken)
    {
        var userId =
            User.GetUserId();

        var message =
            await db.Messages
                .Include(x =>
                    x.Conversation)
                .FirstOrDefaultAsync(
                    x =>
                        x.Id == id &&
                        x.Conversation.UserId ==
                        userId,
                    cancellationToken)
            ?? throw new NotFoundException(
                "Message was not found.");

        // -----------------------------------------------------
        // Feedback type
        // -----------------------------------------------------

        if (!Enum.TryParse<FeedbackType>(
                request.Type,
                true,
                out var feedbackType))
        {
            feedbackType =
                FeedbackType.Other;
        }

        // -----------------------------------------------------
        // Rating
        // -----------------------------------------------------

        if (request.Rating is < 1 or > 5)
        {
            throw new ArgumentOutOfRangeException(
                nameof(request.Rating),
                "Rating must be between 1 and 5.");
        }

        var feedback =
            UserFeedback.Create(
                userId,
                feedbackType,
                message.Id,
                message.ConversationId,
                request.Rating,
                request.Comment);

        db.UserFeedback.Add(
            feedback);

        await db.SaveChangesAsync(
            cancellationToken);

        return CreatedSuccess<object>(
            new
            {
                message.Id
            },
            "Feedback submitted successfully.");
    }

    // =========================================================
    // GET ATTACHMENTS
    // =========================================================

    [HttpGet("messages/{id:guid}/attachments")]
    public async Task<ActionResult<ApiResponse<object>>> Attachments(
        Guid id,
        CancellationToken cancellationToken)
    {
        var userId =
            User.GetUserId();

        var messageExists =
            await db.Messages
                .AnyAsync(
                    x =>
                        x.Id == id &&
                        x.Conversation.UserId ==
                        userId,
                    cancellationToken);

        if (!messageExists)
        {
            throw new NotFoundException(
                "Message was not found.");
        }

        var items =
            await db.MessageAttachments
                .AsNoTracking()
                .Where(x =>
                    x.MessageId == id)
                .Select(x =>
                    new
                    {
                        x.Id,
                        x.OriginalFileName,
                        x.ContentType,
                        x.FileSize,
                        x.FileHash,
                        x.CreatedAtUtc
                    })
                .ToListAsync(
                    cancellationToken);

        return Success<object>(
            items,
            "Message attachments retrieved successfully.");
    }

    // =========================================================
    // UPLOAD ATTACHMENT
    // =========================================================

    [HttpPost("messages/{id:guid}/attachments")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(30 * 1024 * 1024)]
    public async Task<ActionResult<ApiResponse<object>>> UploadAttachment(
        Guid id,
        [FromForm] UploadAttachmentRequest request,
        CancellationToken cancellationToken)
    {
        // -----------------------------------------------------
        // Feature flag
        // -----------------------------------------------------

        await features.EnsureEnabledAsync(
            "AllowFileUploads",
            cancellationToken);

        var userId =
            User.GetUserId();

        // -----------------------------------------------------
        // Ensure message belongs to current user
        // -----------------------------------------------------

        var messageExists =
            await db.Messages
                .AnyAsync(
                    x =>
                        x.Id == id &&
                        x.Conversation.UserId ==
                        userId,
                    cancellationToken);

        if (!messageExists)
        {
            throw new NotFoundException(
                "Message was not found.");
        }

        // -----------------------------------------------------
        // File
        // -----------------------------------------------------

        var file =
            request.File;

        if (file is null)
        {
            throw new FileUploadException(
                "Attachment file is required.");
        }

        // -----------------------------------------------------
        // Maximum size
        // -----------------------------------------------------

        var maximumSizeMb =
            configuration.GetValue(
                "FileStorage:MaximumAttachmentSizeMb",
                25);

        var maximumBytes =
            maximumSizeMb *
            1024L *
            1024L;

        if (file.Length <= 0)
        {
            throw new FileUploadException(
                "Attachment file cannot be empty.");
        }

        if (file.Length >
            maximumBytes)
        {
            throw new FileUploadException(
                $"Attachment cannot exceed {maximumSizeMb} MB.");
        }

        // -----------------------------------------------------
        // Filename
        // -----------------------------------------------------

        var originalFileName =
            Path.GetFileName(
                file.FileName);

        if (string.IsNullOrWhiteSpace(
                originalFileName))
        {
            throw new FileUploadException(
                "Attachment filename is invalid.");
        }

        // -----------------------------------------------------
        // Extension
        // -----------------------------------------------------

        var extension =
            Path.GetExtension(
                originalFileName);

        var allowedExtensions =
            new HashSet<string>(
                StringComparer.OrdinalIgnoreCase)
            {
                ".txt",
                ".md",
                ".pdf",
                ".docx",
                ".csv",
                ".json",
                ".png",
                ".jpg",
                ".jpeg",
                ".webp"
            };

        if (!allowedExtensions.Contains(
                extension))
        {
            throw new FileUploadException(
                "This attachment type is not allowed.");
        }

        // -----------------------------------------------------
        // Read binary data
        // -----------------------------------------------------

        await using var memoryStream =
            new MemoryStream();

        await file.CopyToAsync(
            memoryStream,
            cancellationToken);

        var binaryData =
            memoryStream.ToArray();

        if (binaryData.Length == 0)
        {
            throw new FileUploadException(
                "Attachment file is empty.");
        }

        // -----------------------------------------------------
        // SHA256
        // -----------------------------------------------------

        var fileHash =
            Convert
                .ToHexString(
                    SHA256.HashData(
                        binaryData))
                .ToLowerInvariant();

        // -----------------------------------------------------
        // Create attachment
        // -----------------------------------------------------

        var attachment =
            MessageAttachment.Create(
                id,
                userId,
                originalFileName,
                file.ContentType,
                binaryData,
                fileHash);

        db.MessageAttachments.Add(
            attachment);

        await db.SaveChangesAsync(
            cancellationToken);

        return CreatedSuccess<object>(
            new
            {
                attachment.Id,
                attachment.OriginalFileName,
                attachment.ContentType,
                attachment.FileSize,
                attachment.FileHash
            },
            "Attachment uploaded successfully.");
    }

    // =========================================================
    // DOWNLOAD ATTACHMENT
    // =========================================================

    [HttpGet("attachments/{attachmentId:guid}/download")]
    public async Task<IActionResult> DownloadAttachment(
        Guid attachmentId,
        CancellationToken cancellationToken)
    {
        var userId =
            User.GetUserId();

        var attachment =
            await db.MessageAttachments
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x =>
                        x.Id ==
                        attachmentId &&
                        x.Message
                            .Conversation
                            .UserId ==
                        userId,
                    cancellationToken)
            ?? throw new NotFoundException(
                "Attachment was not found.");

        return File(
            attachment.BinaryData,
            attachment.ContentType,
            attachment.OriginalFileName);
    }

    // =========================================================
    // ENSURE CONVERSATION OWNER
    // =========================================================

    private async Task<Conversation> EnsureConversationOwner(
        Guid conversationId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        return await db.Conversations
            .FirstOrDefaultAsync(
                x =>
                    x.Id ==
                    conversationId &&
                    x.UserId ==
                    userId,
                cancellationToken)
            ?? throw new NotFoundException(
                "Conversation was not found.");
    }

    // =========================================================
    // MAP MESSAGE
    // =========================================================

    private static MessageResponse Map(
        Message message)
    {
        return new MessageResponse(
            message.Id,
            message.ConversationId,
            message.Role.ToString(),
            message.Content,
            message.Status.ToString(),
            message.AiModelId,
            message.TotalTokenCount,
            message.ProcessingDurationMs,
            message.CreatedAtUtc,
            message.IsEdited);
    }

    // =========================================================
    // REQUEST MODELS
    // =========================================================

    public sealed record StopRequest(
        string OperationId);

    public sealed class UploadAttachmentRequest
    {
        public IFormFile File { get; init; } = default!;
    }
}