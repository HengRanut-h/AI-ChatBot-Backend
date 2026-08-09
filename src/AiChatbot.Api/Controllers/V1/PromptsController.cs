using AiChatbot.Api.Extensions;

using AiChatbot.Application.Common.Exceptions;
using AiChatbot.Application.Common.Models;
using AiChatbot.Application.Common.Security;

using AiChatbot.Domain.Modules.Models.Entities;

using AiChatbot.Persistence;

using Asp.Versioning;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AiChatbot.Api.Controllers.V1;

[ApiVersion(1.0)]
[Authorize(Policy = Permissions.SettingsManage)]
[Route("api/v{version:apiVersion}/admin/prompts")]
public sealed class PromptsController(
    ApplicationDbContext db)
    : ApiControllerBase
{
    // =========================================================
    // GET ALL SYSTEM PROMPTS
    // =========================================================

    [HttpGet]
    public async Task<ActionResult<ApiResponse<object>>> GetAll(
        CancellationToken cancellationToken)
    {
        var items =
            await db.SystemPrompts
                .AsNoTracking()
                .OrderByDescending(
                    x => x.IsDefault)
                .ThenBy(
                    x => x.Name)
                .Select(
                    x => new
                    {
                        x.Id,
                        x.Name,
                        x.Description,
                        x.Content,
                        x.Category,
                        x.IsDefault,
                        x.IsActive,
                        x.CreatedAtUtc,
                        x.UpdatedAtUtc
                    })
                .ToListAsync(
                    cancellationToken);

        return Success<object>(
            items,
            "System prompts retrieved successfully.");
    }

    // =========================================================
    // GET SYSTEM PROMPT BY ID
    // =========================================================

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var item =
            await db.SystemPrompts
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.Id == id,
                    cancellationToken)
            ?? throw new NotFoundException(
                "System prompt was not found.");

        return Success<object>(
            new
            {
                item.Id,
                item.Name,
                item.Description,
                item.Content,
                item.Category,
                item.IsDefault,
                item.IsActive,
                item.CreatedAtUtc,
                item.UpdatedAtUtc
            });
    }

    // =========================================================
    // CREATE SYSTEM PROMPT
    // =========================================================

    [HttpPost]
    public async Task<ActionResult<ApiResponse<object>>> Create(
        PromptRequest request,
        CancellationToken cancellationToken)
    {
        Validate(request);

        // A default prompt must always be active.
        if (request.IsDefault &&
            !request.IsActive)
        {
            throw new ConflictException(
                "The default system prompt must be active.");
        }

        if (request.IsDefault)
        {
            await ClearDefaultAsync(
                null,
                cancellationToken);
        }

        var name =
            request.Name.Trim();

        var content =
            request.Content.Trim();

        var category =
            NormalizeCategory(
                request.Category);

        var description =
            NormalizeOptional(
                request.Description);

        var item =
            SystemPrompt.Create(
                name,
                content,
                User.GetUserId(),
                request.IsDefault);

        item.Update(
            name,
            content,
            category,
            description);

        item.SetDefault(
            request.IsDefault);

        item.SetActive(
            request.IsActive);

        db.SystemPrompts.Add(
            item);

        await db.SaveChangesAsync(
            cancellationToken);

        return CreatedSuccess<object>(
            new
            {
                item.Id,
                item.Name,
                item.Content,
                item.Category,
                item.Description,
                item.IsDefault,
                item.IsActive
            },
            "System prompt created successfully.");
    }

    // =========================================================
    // UPDATE SYSTEM PROMPT
    // =========================================================

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> Update(
        Guid id,
        PromptRequest request,
        CancellationToken cancellationToken)
    {
        Validate(request);

        var item =
            await db.SystemPrompts
                .FirstOrDefaultAsync(
                    x => x.Id == id,
                    cancellationToken)
            ?? throw new NotFoundException(
                "System prompt was not found.");

        // -----------------------------------------------------
        // Default prompt must be active
        // -----------------------------------------------------

        if (request.IsDefault &&
            !request.IsActive)
        {
            throw new ConflictException(
                "The default system prompt must be active.");
        }

        // -----------------------------------------------------
        // Handle default state
        // -----------------------------------------------------

        if (request.IsDefault)
        {
            await ClearDefaultAsync(
                id,
                cancellationToken);
        }
        else if (item.IsDefault)
        {
            throw new ConflictException(
                "Choose another default system prompt before removing the current default.");
        }

        var name =
            request.Name.Trim();

        var content =
            request.Content.Trim();

        var category =
            NormalizeCategory(
                request.Category);

        var description =
            NormalizeOptional(
                request.Description);

        item.Update(
            name,
            content,
            category,
            description);

        item.SetDefault(
            request.IsDefault);

        item.SetActive(
            request.IsActive);

        await db.SaveChangesAsync(
            cancellationToken);

        return Success<object>(
            new
            {
                item.Id,
                item.Name,
                item.Content,
                item.Category,
                item.Description,
                item.IsDefault,
                item.IsActive
            },
            "System prompt updated successfully.");
    }

    // =========================================================
    // SET DEFAULT SYSTEM PROMPT
    // =========================================================

    [HttpPatch("{id:guid}/set-default")]
    public async Task<ActionResult<ApiResponse<object>>> SetDefault(
        Guid id,
        CancellationToken cancellationToken)
    {
        var item =
            await db.SystemPrompts
                .FirstOrDefaultAsync(
                    x => x.Id == id,
                    cancellationToken)
            ?? throw new NotFoundException(
                "System prompt was not found.");

        if (!item.IsActive)
        {
            throw new ConflictException(
                "An inactive system prompt cannot become the default prompt.");
        }

        await ClearDefaultAsync(
            id,
            cancellationToken);

        item.SetDefault(
            true);

        await db.SaveChangesAsync(
            cancellationToken);

        return Success<object>(
            new
            {
                item.Id,
                item.IsDefault
            },
            "Default system prompt updated successfully.");
    }

    // =========================================================
    // SET ACTIVE / INACTIVE
    // =========================================================

    [HttpPatch("{id:guid}/active")]
    public async Task<ActionResult<ApiResponse<object>>> SetActive(
        Guid id,
        ActivePromptRequest request,
        CancellationToken cancellationToken)
    {
        var item =
            await db.SystemPrompts
                .FirstOrDefaultAsync(
                    x => x.Id == id,
                    cancellationToken)
            ?? throw new NotFoundException(
                "System prompt was not found.");

        if (!request.IsActive &&
            item.IsDefault)
        {
            throw new ConflictException(
                "The default system prompt cannot be deactivated.");
        }

        item.SetActive(
            request.IsActive);

        await db.SaveChangesAsync(
            cancellationToken);

        return Success<object>(
            new
            {
                item.Id,
                item.IsActive
            },
            "System prompt status updated successfully.");
    }

    // =========================================================
    // DELETE SYSTEM PROMPT
    // =========================================================

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> Delete(
        Guid id,
        CancellationToken cancellationToken)
    {
        var item =
            await db.SystemPrompts
                .FirstOrDefaultAsync(
                    x => x.Id == id,
                    cancellationToken)
            ?? throw new NotFoundException(
                "System prompt was not found.");

        if (item.IsDefault)
        {
            throw new ConflictException(
                "The default system prompt cannot be deleted.");
        }

        item.SoftDelete(
            User.GetUserId());

        await db.SaveChangesAsync(
            cancellationToken);

        return Success<object>(
            new
            {
                item.Id
            },
            "System prompt deleted successfully.");
    }

    // =========================================================
    // CLEAR CURRENT DEFAULT
    // =========================================================

    private async Task ClearDefaultAsync(
        Guid? exceptId,
        CancellationToken cancellationToken)
    {
        var currentDefaults =
            await db.SystemPrompts
                .Where(
                    x =>
                        x.IsDefault &&
                        (!exceptId.HasValue ||
                         x.Id != exceptId.Value))
                .ToListAsync(
                    cancellationToken);

        foreach (var prompt in
                 currentDefaults)
        {
            prompt.SetDefault(
                false);
        }
    }

    // =========================================================
    // VALIDATION
    // =========================================================

    private static void Validate(
        PromptRequest request)
    {
        if (string.IsNullOrWhiteSpace(
                request.Name))
        {
            throw new ArgumentException(
                "Prompt name is required.",
                nameof(request.Name));
        }

        if (request.Name.Trim().Length >
            200)
        {
            throw new ArgumentException(
                "Prompt name cannot exceed 200 characters.",
                nameof(request.Name));
        }

        if (string.IsNullOrWhiteSpace(
                request.Content))
        {
            throw new ArgumentException(
                "Prompt content is required.",
                nameof(request.Content));
        }
    }

    // =========================================================
    // NORMALIZE CATEGORY
    // =========================================================

    private static string NormalizeCategory(
        string? category)
    {
        return string.IsNullOrWhiteSpace(
                category)
            ? "General"
            : category.Trim();
    }

    // =========================================================
    // NORMALIZE OPTIONAL VALUE
    // =========================================================

    private static string? NormalizeOptional(
        string? value)
    {
        return string.IsNullOrWhiteSpace(
                value)
            ? null
            : value.Trim();
    }

    // =========================================================
    // REQUESTS
    // =========================================================

    public sealed record PromptRequest(
        string Name,
        string Content,
        string Category = "General",
        string? Description = null,
        bool IsDefault = false,
        bool IsActive = true);

    public sealed record ActivePromptRequest(
        bool IsActive);
}