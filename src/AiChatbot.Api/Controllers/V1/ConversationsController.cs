using System.Text;

using AiChatbot.Api.Extensions;
using AiChatbot.Api.Services;

using AiChatbot.Application.Common.Exceptions;
using AiChatbot.Application.Common.Models;
using AiChatbot.Application.Contracts.Conversations;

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
[Route("api/v{version:apiVersion}/conversations")]
public sealed class ConversationsController(
    ApplicationDbContext db,
    FeatureGate features)
    : ApiControllerBase
{
    // =========================================================
    // GET ALL
    // =========================================================

    [HttpGet]
    public async Task<
        ActionResult<ApiResponse<PagedResult<ConversationResponse>>>> GetAll(
        [FromQuery] string? search,
        [FromQuery] ConversationStatus? status,
        [FromQuery] Guid? modelId,
        [FromQuery] bool? isPinned,
        [FromQuery] bool? isArchived,
        [FromQuery] DateTimeOffset? createdFrom,
        [FromQuery] DateTimeOffset? createdTo,
        [FromQuery] string sortBy = "updatedAt",
        [FromQuery] string sortDirection = "desc",
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        ValidatePagination(
            pageNumber,
            pageSize);

        ValidateDateRange(
            createdFrom,
            createdTo);

        ValidateSortDirection(
            sortDirection);

        var userId =
            User.GetUserId();

        var query = db.Conversations
            .AsNoTracking()
            .Where(x =>
                x.UserId == userId);

        // -----------------------------------------------------
        // Search
        // -----------------------------------------------------

        if (!string.IsNullOrWhiteSpace(
                search))
        {
            var keyword =
                search.Trim();

            query = query.Where(
                x =>
                    x.Title.Contains(
                        keyword));
        }

        // -----------------------------------------------------
        // Status
        // -----------------------------------------------------

        if (status.HasValue)
        {
            query = query.Where(
                x =>
                    x.Status ==
                    status.Value);
        }

        // -----------------------------------------------------
        // Model
        // -----------------------------------------------------

        if (modelId.HasValue)
        {
            if (modelId.Value ==
                Guid.Empty)
            {
                throw new ArgumentException(
                    "Model id cannot be empty.",
                    nameof(modelId));
            }

            query = query.Where(
                x =>
                    x.AiModelId ==
                    modelId.Value);
        }

        // -----------------------------------------------------
        // Pin
        // -----------------------------------------------------

        if (isPinned.HasValue)
        {
            query = query.Where(
                x =>
                    x.IsPinned ==
                    isPinned.Value);
        }

        // -----------------------------------------------------
        // Archive
        // -----------------------------------------------------

        if (isArchived.HasValue)
        {
            query = query.Where(
                x =>
                    x.IsArchived ==
                    isArchived.Value);
        }

        // -----------------------------------------------------
        // Date range
        // -----------------------------------------------------

        if (createdFrom.HasValue)
        {
            query = query.Where(
                x =>
                    x.CreatedAtUtc >=
                    createdFrom.Value);
        }

        if (createdTo.HasValue)
        {
            query = query.Where(
                x =>
                    x.CreatedAtUtc <=
                    createdTo.Value);
        }

        // -----------------------------------------------------
        // Count before pagination
        // -----------------------------------------------------

        var total =
            await query.CountAsync(
                cancellationToken);

        // -----------------------------------------------------
        // Sorting
        // -----------------------------------------------------

        query =
            ApplySorting(
                query,
                sortBy,
                sortDirection);

        // -----------------------------------------------------
        // Paging
        // -----------------------------------------------------

        var entities =
            await query
                .Skip(
                    (pageNumber - 1) *
                    pageSize)
                .Take(
                    pageSize)
                .ToListAsync(
                    cancellationToken);

        var items =
            entities
                .Select(Map)
                .ToList();

        var result =
            PagedResult<ConversationResponse>
                .Create(
                    items,
                    pageNumber,
                    pageSize,
                    total);

        return Success(
            result,
            "Conversations retrieved successfully.");
    }

    // =========================================================
    // GET BY ID
    // =========================================================

    [HttpGet("{id:guid}")]
    public async Task<
        ActionResult<ApiResponse<ConversationResponse>>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        ValidateId(
            id);

        var userId =
            User.GetUserId();

        var conversation =
            await db.Conversations
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x =>
                        x.Id == id &&
                        x.UserId == userId,
                    cancellationToken)
            ?? throw new NotFoundException(
                "Conversation was not found.");

        return Success(
            Map(conversation),
            "Conversation retrieved successfully.");
    }

    // =========================================================
    // CREATE
    // =========================================================

    [HttpPost]
    public async Task<
        ActionResult<ApiResponse<ConversationResponse>>> Create(
        CreateConversationRequest request,
        CancellationToken cancellationToken)
    {
        ValidateTitle(
            request.Title,
            required: false);

        var userId =
            User.GetUserId();

        // -----------------------------------------------------
        // Validate model
        // -----------------------------------------------------

        await ValidateModelAsync(
            request.ModelId,
            cancellationToken);

        // -----------------------------------------------------
        // Validate knowledge base
        // -----------------------------------------------------

        await ValidateKnowledgeBaseAsync(
            request.KnowledgeBaseId,
            userId,
            cancellationToken);

        // -----------------------------------------------------
        // Create
        // -----------------------------------------------------

        var conversation =
            Conversation.Create(
                userId,
                NormalizeTitle(
                    request.Title),
                request.ModelId,
                request.KnowledgeBaseId);

        db.Conversations.Add(
            conversation);

        await db.SaveChangesAsync(
            cancellationToken);

        return CreatedSuccess(
            Map(conversation),
            "Conversation created successfully.");
    }

    // =========================================================
    // UPDATE
    // =========================================================

    [HttpPut("{id:guid}")]
    public async Task<
        ActionResult<ApiResponse<ConversationResponse>>> Update(
        Guid id,
        UpdateConversationRequest request,
        CancellationToken cancellationToken)
    {
        ValidateId(
            id);

        ValidateTitle(
            request.Title,
            required: true);

        var userId =
            User.GetUserId();

        var conversation =
            await OwnedAsync(
                id,
                userId,
                cancellationToken);

        // -----------------------------------------------------
        // IMPORTANT:
        // Validate the model on UPDATE too.
        // -----------------------------------------------------

        await ValidateModelAsync(
            request.ModelId,
            cancellationToken);

        // -----------------------------------------------------
        // IMPORTANT:
        // Validate KB ownership on UPDATE too.
        // -----------------------------------------------------

        await ValidateKnowledgeBaseAsync(
            request.KnowledgeBaseId,
            userId,
            cancellationToken);

        // -----------------------------------------------------
        // Update
        // -----------------------------------------------------

        conversation.Rename(
            request.Title.Trim());

        conversation.SetModel(
            request.ModelId);

        conversation.SetKnowledgeBase(
            request.KnowledgeBaseId);

        await db.SaveChangesAsync(
            cancellationToken);

        return Success(
            Map(conversation),
            "Conversation updated successfully.");
    }

    // =========================================================
    // DELETE
    // =========================================================

    [HttpDelete("{id:guid}")]
    public async Task<
        ActionResult<ApiResponse<object>>> Delete(
        Guid id,
        CancellationToken cancellationToken)
    {
        ValidateId(
            id);

        var userId =
            User.GetUserId();

        var conversation =
            await OwnedAsync(
                id,
                userId,
                cancellationToken);

        conversation.SoftDelete(
            userId);

        await db.SaveChangesAsync(
            cancellationToken);

        return Success<object>(
            new
            {
                conversation.Id
            },
            "Conversation deleted successfully.");
    }

    // =========================================================
    // PIN / UNPIN
    // =========================================================

    [HttpPatch("{id:guid}/pin")]
    public async Task<
        ActionResult<ApiResponse<ConversationResponse>>> Pin(
        Guid id,
        [FromBody] ToggleRequest request,
        CancellationToken cancellationToken)
    {
        ValidateId(
            id);

        var userId =
            User.GetUserId();

        var conversation =
            await OwnedAsync(
                id,
                userId,
                cancellationToken);

        conversation.Pin(
            request.Value);

        await db.SaveChangesAsync(
            cancellationToken);

        return Success(
            Map(conversation),
            request.Value
                ? "Conversation pinned successfully."
                : "Conversation unpinned successfully.");
    }

    // =========================================================
    // ARCHIVE / UNARCHIVE
    // =========================================================

    [HttpPatch("{id:guid}/archive")]
    public async Task<
        ActionResult<ApiResponse<ConversationResponse>>> Archive(
        Guid id,
        [FromBody] ToggleRequest request,
        CancellationToken cancellationToken)
    {
        ValidateId(
            id);

        var userId =
            User.GetUserId();

        var conversation =
            await OwnedAsync(
                id,
                userId,
                cancellationToken);

        conversation.Archive(
            request.Value);

        await db.SaveChangesAsync(
            cancellationToken);

        return Success(
            Map(conversation),
            request.Value
                ? "Conversation archived successfully."
                : "Conversation restored successfully.");
    }

    // =========================================================
    // ENABLE PUBLIC SHARING
    // =========================================================

    [HttpPost("{id:guid}/share")]
    public async Task<
        ActionResult<ApiResponse<object>>> Share(
        Guid id,
        CancellationToken cancellationToken)
    {
        ValidateId(
            id);

        await features.EnsureEnabledAsync(
            "AllowPublicConversationSharing",
            cancellationToken);

        var userId =
            User.GetUserId();

        var conversation =
            await OwnedAsync(
                id,
                userId,
                cancellationToken);

        var shareToken =
            conversation.Share();

        await db.SaveChangesAsync(
            cancellationToken);

        return Success<object>(
            new
            {
                shareToken,

                url =
                    $"/shared/{shareToken}"
            },
            "Conversation sharing enabled.");
    }

    // =========================================================
    // DISABLE PUBLIC SHARING
    // =========================================================

    [HttpDelete("{id:guid}/share")]
    public async Task<
        ActionResult<ApiResponse<object>>> Unshare(
        Guid id,
        CancellationToken cancellationToken)
    {
        ValidateId(
            id);

        var userId =
            User.GetUserId();

        var conversation =
            await OwnedAsync(
                id,
                userId,
                cancellationToken);

        conversation.Unshare();

        await db.SaveChangesAsync(
            cancellationToken);

        return Success<object>(
            new
            {
                conversation.Id
            },
            "Conversation sharing disabled.");
    }

    // =========================================================
    // PUBLIC SHARED CONVERSATION
    // =========================================================

    [HttpGet("shared/{shareToken}")]
    [AllowAnonymous]
    public async Task<
        ActionResult<ApiResponse<object>>> Shared(
        string shareToken,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(
                shareToken))
        {
            throw new ArgumentException(
                "Share token is required.",
                nameof(shareToken));
        }

        var normalizedToken =
            shareToken.Trim();

        var conversation =
            await db.Conversations
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x =>
                        x.IsShared &&
                        x.ShareToken ==
                        normalizedToken,
                    cancellationToken)
            ?? throw new NotFoundException(
                "Shared conversation was not found.");

        var messageEntities =
            await db.Messages
                .AsNoTracking()
                .Where(
                    x =>
                        x.ConversationId ==
                        conversation.Id &&
                        x.Status ==
                        MessageStatus.Completed)
                .OrderBy(
                    x =>
                        x.CreatedAtUtc)
                .ToListAsync(
                    cancellationToken);

        var messages =
            messageEntities
                .Select(MapMessage)
                .ToList();

        return Success<object>(
            new
            {
                conversation =
                    Map(conversation),

                messages
            },
            "Shared conversation retrieved successfully.");
    }

    // =========================================================
    // EXPORT MARKDOWN
    // =========================================================

    [HttpGet("{id:guid}/export")]
    public async Task<IActionResult> Export(
        Guid id,
        CancellationToken cancellationToken)
    {
        ValidateId(
            id);

        var userId =
            User.GetUserId();

        var conversation =
            await OwnedAsync(
                id,
                userId,
                cancellationToken);

        var messages =
            await db.Messages
                .AsNoTracking()
                .Where(
                    x =>
                        x.ConversationId ==
                        id)
                .OrderBy(
                    x =>
                        x.CreatedAtUtc)
                .ToListAsync(
                    cancellationToken);

        var builder =
            new StringBuilder();

        builder
            .AppendLine(
                $"# {conversation.Title}")
            .AppendLine();

        foreach (var message
                 in messages)
        {
            builder
                .AppendLine(
                    $"## {message.Role}")
                .AppendLine(
                    message.Content)
                .AppendLine();
        }

        var bytes =
            Encoding.UTF8.GetBytes(
                builder.ToString());

        return File(
            bytes,
            "text/markdown; charset=utf-8",
            $"conversation-{id}.md");
    }

    // =========================================================
    // OWNED CONVERSATION
    // =========================================================

    private async Task<Conversation> OwnedAsync(
        Guid id,
        Guid userId,
        CancellationToken cancellationToken)
    {
        return await db.Conversations
            .FirstOrDefaultAsync(
                x =>
                    x.Id == id &&
                    x.UserId == userId,
                cancellationToken)
            ?? throw new NotFoundException(
                "Conversation was not found.");
    }

    // =========================================================
    // VALIDATE MODEL
    // =========================================================

    private async Task ValidateModelAsync(
        Guid? modelId,
        CancellationToken cancellationToken)
    {
        if (!modelId.HasValue)
        {
            return;
        }

        if (modelId.Value ==
            Guid.Empty)
        {
            throw new ArgumentException(
                "Model id cannot be empty.",
                nameof(modelId));
        }

        var exists =
            await db.AiModels
                .AsNoTracking()
                .AnyAsync(
                    x =>
                        x.Id == modelId.Value &&
                        x.IsActive,
                    cancellationToken);

        if (!exists)
        {
            throw new NotFoundException(
                "Selected model does not exist or is not active.");
        }
    }

    // =========================================================
    // VALIDATE KNOWLEDGE BASE
    // =========================================================

    private async Task ValidateKnowledgeBaseAsync(
        Guid? knowledgeBaseId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        if (!knowledgeBaseId.HasValue)
        {
            return;
        }

        if (knowledgeBaseId.Value ==
            Guid.Empty)
        {
            throw new ArgumentException(
                "Knowledge base id cannot be empty.",
                nameof(knowledgeBaseId));
        }

        var exists =
            await db.KnowledgeBases
                .AsNoTracking()
                .AnyAsync(
                    x =>
                        x.Id ==
                        knowledgeBaseId.Value &&
                        x.OwnerUserId ==
                        userId,
                    cancellationToken);

        if (!exists)
        {
            throw new NotFoundException(
                "Knowledge base was not found.");
        }
    }

    // =========================================================
    // SORTING
    // =========================================================

    private static IQueryable<Conversation> ApplySorting(
        IQueryable<Conversation> query,
        string sortBy,
        string sortDirection)
    {
        var descending =
            sortDirection.Equals(
                "desc",
                StringComparison.OrdinalIgnoreCase);

        var field =
            string.IsNullOrWhiteSpace(
                sortBy)
                ? "updatedat"
                : sortBy
                    .Trim()
                    .ToLowerInvariant();

        return field switch
        {
            "createdat" =>
                descending
                    ? query.OrderByDescending(
                        x => x.CreatedAtUtc)
                    : query.OrderBy(
                        x => x.CreatedAtUtc),

            "lastmessageat" =>
                descending
                    ? query.OrderByDescending(
                        x => x.LastMessageAtUtc)
                    : query.OrderBy(
                        x => x.LastMessageAtUtc),

            "title" =>
                descending
                    ? query.OrderByDescending(
                        x => x.Title)
                    : query.OrderBy(
                        x => x.Title),

            "updatedat" =>
                descending
                    ? query.OrderByDescending(
                        x =>
                            x.UpdatedAtUtc ??
                            x.CreatedAtUtc)
                    : query.OrderBy(
                        x =>
                            x.UpdatedAtUtc ??
                            x.CreatedAtUtc),

            _ =>
                throw new ArgumentException(
                    "sortBy must be one of: updatedAt, createdAt, lastMessageAt, title.",
                    nameof(sortBy))
        };
    }

    // =========================================================
    // MAP CONVERSATION
    // =========================================================

    private static ConversationResponse Map(
        Conversation conversation)
    {
        return new ConversationResponse(
            conversation.Id,
            conversation.Title,
            conversation.Status.ToString(),
            conversation.IsPinned,
            conversation.IsArchived,
            conversation.IsShared,
            conversation.ShareToken,
            conversation.AiModelId,
            conversation.KnowledgeBaseId,
            conversation.CreatedAtUtc,
            conversation.LastMessageAtUtc,
            conversation.TotalMessages);
    }

    // =========================================================
    // MAP MESSAGE
    // =========================================================

    private static MessageResponse MapMessage(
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
    // VALIDATE PAGINATION
    // =========================================================

    private static void ValidatePagination(
        int pageNumber,
        int pageSize)
    {
        if (pageNumber < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pageNumber),
                "pageNumber must be greater than zero.");
        }

        if (pageSize is < 1 or > 100)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pageSize),
                "pageSize must be between 1 and 100.");
        }
    }

    // =========================================================
    // VALIDATE DATE RANGE
    // =========================================================

    private static void ValidateDateRange(
        DateTimeOffset? createdFrom,
        DateTimeOffset? createdTo)
    {
        if (
            createdFrom.HasValue &&
            createdTo.HasValue &&
            createdTo.Value <
            createdFrom.Value)
        {
            throw new ArgumentException(
                "createdTo cannot be earlier than createdFrom.");
        }
    }

    // =========================================================
    // VALIDATE SORT DIRECTION
    // =========================================================

    private static void ValidateSortDirection(
        string sortDirection)
    {
        if (
            !sortDirection.Equals(
                "asc",
                StringComparison.OrdinalIgnoreCase) &&
            !sortDirection.Equals(
                "desc",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException(
                "sortDirection must be either 'asc' or 'desc'.",
                nameof(sortDirection));
        }
    }

    // =========================================================
    // VALIDATE TITLE
    // =========================================================

    private static void ValidateTitle(
        string? title,
        bool required)
    {
        if (required &&
            string.IsNullOrWhiteSpace(
                title))
        {
            throw new ArgumentException(
                "Conversation title is required.",
                nameof(title));
        }

        if (!string.IsNullOrWhiteSpace(
                title) &&
            title.Trim().Length > 200)
        {
            throw new ArgumentException(
                "Conversation title cannot exceed 200 characters.",
                nameof(title));
        }
    }

    // =========================================================
    // NORMALIZE TITLE
    // =========================================================

    private static string? NormalizeTitle(
        string? title)
    {
        return string.IsNullOrWhiteSpace(
                title)
            ? null
            : title.Trim();
    }

    // =========================================================
    // VALIDATE ID
    // =========================================================

    private static void ValidateId(
        Guid id)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException(
                "Id cannot be empty.",
                nameof(id));
        }
    }

    // =========================================================
    // REQUEST
    // =========================================================

    public sealed record ToggleRequest(
        bool Value);
}