using System.Text.Json;

using AiChatbot.Api.Extensions;
using AiChatbot.Application.Common.Exceptions;
using AiChatbot.Application.Common.Models;
using AiChatbot.Application.Common.Security;
using AiChatbot.Domain.Modules.Administration.Enums;
using AiChatbot.Persistence;

using Asp.Versioning;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AiChatbot.Api.Controllers.V1;

[ApiVersion(1.0)]
[Authorize(Policy = Permissions.SettingsManage)]
[Route("api/v{version:apiVersion}/admin")]
public sealed class AdminConfigurationController(
    ApplicationDbContext db)
    : ApiControllerBase
{
    // =========================================================
    // FEATURE FLAGS
    // =========================================================

    [HttpGet("feature-flags")]
    public async Task<ActionResult<ApiResponse<object>>> FeatureFlags(
        CancellationToken cancellationToken)
    {
        var items = await db.FeatureFlags
            .AsNoTracking()
            .OrderBy(x => x.Key)
            .Select(x => new
            {
                x.Id,
                x.Key,
                x.Name,
                x.Description,
                x.IsEnabled,
                x.ConfigurationJson,
                x.UpdatedByUserId,
                x.UpdatedAtUtc
            })
            .ToListAsync(cancellationToken);

        return Success<object>(items);
    }

    [HttpPut("feature-flags/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateFeatureFlag(
        Guid id,
        UpdateFeatureFlagRequest request,
        CancellationToken cancellationToken)
    {
        var flag = await db.FeatureFlags
            .FirstOrDefaultAsync(
                x => x.Id == id,
                cancellationToken)
            ?? throw new NotFoundException(
                "Feature flag was not found.");

        ValidateConfigurationJson(
            request.ConfigurationJson);

        flag.Update(
            request.IsEnabled,
            request.ConfigurationJson,
            User.GetUserId());

        await db.SaveChangesAsync(
            cancellationToken);

        return Success<object>(
            new
            {
                flag.Id,
                flag.Key,
                flag.IsEnabled,
                flag.ConfigurationJson,
                flag.UpdatedAtUtc
            },
            "Feature flag updated successfully.");
    }

    // =========================================================
    // SYSTEM SETTINGS
    // =========================================================

    [HttpGet("settings")]
    public async Task<ActionResult<ApiResponse<object>>> Settings(
        CancellationToken cancellationToken)
    {
        var items = await db.SystemSettings
            .AsNoTracking()
            .OrderBy(x => x.Group)
            .ThenBy(x => x.Key)
            .Select(x => new
            {
                x.Id,
                x.Key,
                x.Group,

                Value = x.IsSecret
                    ? "********"
                    : x.Value,

                x.ValueType,
                x.Description,
                x.IsSecret,
                x.UpdatedAtUtc
            })
            .ToListAsync(cancellationToken);

        return Success<object>(items);
    }

    [HttpPut("settings")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateSettings(
        IReadOnlyList<UpdateSettingRequest> requests,
        CancellationToken cancellationToken)
    {
        if (requests.Count == 0)
        {
            throw new ArgumentException(
                "At least one setting is required.");
        }

        var ids = requests
            .Select(x => x.Id)
            .Distinct()
            .ToList();

        var settings = await db.SystemSettings
            .Where(x => ids.Contains(x.Id))
            .ToListAsync(cancellationToken);

        if (settings.Count != ids.Count)
        {
            throw new NotFoundException(
                "One or more settings were not found.");
        }

        var requestById = requests
            .GroupBy(x => x.Id)
            .ToDictionary(
                x => x.Key,
                x => x.First());

        foreach (var setting in settings)
        {
            var request =
                requestById[setting.Id];

            setting.SetValue(
                request.Value,
                User.GetUserId());
        }

        await db.SaveChangesAsync(
            cancellationToken);

        return Success<object>(
            new
            {
                updated = settings.Count
            },
            "Settings updated successfully.");
    }

    // =========================================================
    // FEEDBACK
    // =========================================================

    [HttpGet("feedback")]
    public async Task<ActionResult<ApiResponse<object>>> Feedback(
        [FromQuery] FeedbackStatus? status,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        ValidatePagination(
            pageNumber,
            pageSize);

        var query = db.UserFeedback
            .AsNoTracking()
            .AsQueryable();

        if (status.HasValue)
        {
            query = query.Where(
                x => x.Status == status.Value);
        }

        query = query.OrderByDescending(
            x => x.CreatedAtUtc);

        var total = await query.CountAsync(
            cancellationToken);

        var entities = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = entities
            .Select(x => (object)new
            {
                x.Id,
                x.UserId,
                x.ConversationId,
                x.MessageId,
                x.Rating,

                Type =
                    x.Type.ToString(),

                Status =
                    x.Status.ToString(),

                x.Comment,
                x.AdministratorNote,
                x.ReviewedByUserId,
                x.ReviewedAtUtc,
                x.CreatedAtUtc
            })
            .ToList();

        var result =
            PagedResult<object>.Create(
                items,
                pageNumber,
                pageSize,
                total);

        return Success<object>(result);
    }

    [HttpPut("feedback/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> ReviewFeedback(
        Guid id,
        ReviewFeedbackRequest request,
        CancellationToken cancellationToken)
    {
        var item = await db.UserFeedback
            .FirstOrDefaultAsync(
                x => x.Id == id,
                cancellationToken)
            ?? throw new NotFoundException(
                "Feedback was not found.");

        item.Review(
            request.Status,
            request.Note,
            User.GetUserId());

        await db.SaveChangesAsync(
            cancellationToken);

        return Success<object>(
            new
            {
                item.Id,

                Status =
                    item.Status.ToString(),

                item.AdministratorNote,
                item.ReviewedAtUtc
            },
            "Feedback reviewed successfully.");
    }

    // =========================================================
    // HELPERS
    // =========================================================

    private static void ValidateConfigurationJson(
        string? configurationJson)
    {
        var json =
            string.IsNullOrWhiteSpace(configurationJson)
                ? "{}"
                : configurationJson;

        try
        {
            using var document =
                JsonDocument.Parse(json);
        }
        catch (JsonException exception)
        {
            throw new ArgumentException(
                "ConfigurationJson must be valid JSON.",
                nameof(configurationJson),
                exception);
        }
    }

    private static void ValidatePagination(
        int pageNumber,
        int pageSize)
    {
        if (pageNumber < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pageNumber),
                "Page number must be greater than 0.");
        }

        if (pageSize is < 1 or > 100)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pageSize),
                "Page size must be between 1 and 100.");
        }
    }

    // =========================================================
    // REQUESTS
    // =========================================================

    public sealed record UpdateFeatureFlagRequest(
        bool IsEnabled,
        string ConfigurationJson = "{}");

    public sealed record UpdateSettingRequest(
        Guid Id,
        string Value);

    public sealed record ReviewFeedbackRequest(
        FeedbackStatus Status,
        string? Note);
}