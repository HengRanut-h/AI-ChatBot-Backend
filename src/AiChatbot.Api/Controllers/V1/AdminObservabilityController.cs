using AiChatbot.Application.Common.Models;
using AiChatbot.Application.Common.Security;
using AiChatbot.Domain.Modules.Administration.Enums;
using AiChatbot.Domain.Modules.Identity.Enums;
using AiChatbot.Domain.Modules.Knowledge.Enums;
using AiChatbot.Domain.Modules.Training.Enums;
using AiChatbot.Persistence;

using Asp.Versioning;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AiChatbot.Api.Controllers.V1;

[ApiVersion(1.0)]
[Authorize]
[Route("api/v{version:apiVersion}/admin")]
public sealed class AdminObservabilityController(
    ApplicationDbContext db)
    : ApiControllerBase
{
    // =========================================================
    // DASHBOARD
    // =========================================================

    [HttpGet("dashboard")]
    [Authorize(Policy = Permissions.UsageView)]
    public async Task<ActionResult<ApiResponse<object>>> Dashboard(
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        CancellationToken cancellationToken)
    {
        var start =
            from ?? DateTimeOffset.UtcNow.AddDays(-30);

        var end =
            to ?? DateTimeOffset.UtcNow;

        ValidateDateRange(
            start,
            end);

        var usageQuery = db.UsageLogs
            .AsNoTracking()
            .Where(x =>
                x.OccurredAtUtc >= start &&
                x.OccurredAtUtc <= end);

        var totalUsers =
            await db.Users
                .CountAsync(cancellationToken);

        var activeUsers =
            await db.Users
                .CountAsync(
                    x => x.Status == UserStatus.Active,
                    cancellationToken);

        var totalConversations =
            await db.Conversations
                .CountAsync(cancellationToken);

        var totalMessages =
            await db.Messages
                .CountAsync(cancellationToken);

        var activeModels =
            await db.AiModels
                .CountAsync(
                    x => x.IsActive,
                    cancellationToken);

        var failedAiRequests =
            await usageQuery
                .CountAsync(
                    x => !x.Succeeded,
                    cancellationToken);

        var totalInputTokens =
            await usageQuery
                .SumAsync(
                    x => (long?)x.PromptTokens,
                    cancellationToken)
            ?? 0;

        var totalOutputTokens =
            await usageQuery
                .SumAsync(
                    x => (long?)x.CompletionTokens,
                    cancellationToken)
            ?? 0;

        var averageResponseTimeMs =
            await usageQuery
                .AverageAsync(
                    x => (double?)x.DurationMilliseconds,
                    cancellationToken)
            ?? 0;

        var uploadedDocuments =
            await db.KnowledgeDocuments
                .CountAsync(cancellationToken);

        var pendingDocuments =
            await db.KnowledgeDocuments
                .CountAsync(
                    x =>
                        x.ProcessingStatus ==
                        DocumentProcessingStatus.Pending,
                    cancellationToken);

        var activeTrainingJobs =
            await db.TrainingJobs
                .CountAsync(
                    x =>
                        x.Status == TrainingJobStatus.Training ||
                        x.Status == TrainingJobStatus.Pending ||
                        x.Status == TrainingJobStatus.Queued ||
                        x.Status == TrainingJobStatus.Preparing ||
                        x.Status == TrainingJobStatus.Validating,
                    cancellationToken);

        var failedTrainingJobs =
            await db.TrainingJobs
                .CountAsync(
                    x =>
                        x.Status == TrainingJobStatus.Failed,
                    cancellationToken);

        var data = new
        {
            period = new
            {
                from = start,
                to = end
            },

            totalUsers,
            activeUsers,

            totalConversations,
            totalMessages,

            activeModels,

            failedAiRequests,

            totalInputTokens,
            totalOutputTokens,

            totalTokens =
                totalInputTokens +
                totalOutputTokens,

            averageResponseTimeMs,

            uploadedDocuments,
            pendingDocuments,

            activeTrainingJobs,
            failedTrainingJobs
        };

        return Success<object>(
            data,
            "Administration dashboard retrieved successfully.");
    }

    // =========================================================
    // AI USAGE
    // =========================================================

    [HttpGet("usage")]
    [Authorize(Policy = Permissions.UsageView)]
    public async Task<ActionResult<ApiResponse<object>>> Usage(
        [FromQuery] Guid? userId,
        [FromQuery] Guid? modelId,
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        ValidatePage(
            pageNumber,
            pageSize);

        ValidateOptionalDateRange(
            from,
            to);

        var query = db.UsageLogs
            .AsNoTracking()
            .AsQueryable();

        if (userId.HasValue)
        {
            query = query.Where(
                x => x.UserId == userId.Value);
        }

        if (modelId.HasValue)
        {
            query = query.Where(
                x => x.ModelId == modelId.Value);
        }

        if (from.HasValue)
        {
            query = query.Where(
                x => x.OccurredAtUtc >= from.Value);
        }

        if (to.HasValue)
        {
            query = query.Where(
                x => x.OccurredAtUtc <= to.Value);
        }

        var total =
            await query.CountAsync(
                cancellationToken);

        var entities =
            await query
                .OrderByDescending(
                    x => x.OccurredAtUtc)
                .Skip(
                    (pageNumber - 1) *
                    pageSize)
                .Take(pageSize)
                .ToListAsync(
                    cancellationToken);

        var items =
            entities
                .Select(x => (object)new
                {
                    x.Id,

                    x.UserId,
                    x.ConversationId,
                    x.MessageId,

                    x.ModelId,
                    x.Provider,

                    x.PromptTokens,
                    x.CompletionTokens,
                    x.TotalTokens,

                    x.DurationMilliseconds,

                    x.Succeeded,
                    x.ErrorCode,

                    x.OccurredAtUtc
                })
                .ToList();

        var result =
            PagedResult<object>.Create(
                items,
                pageNumber,
                pageSize,
                total);

        return Success<object>(
            result,
            "Usage logs retrieved successfully.");
    }

    // =========================================================
    // AUDIT LOGS
    // =========================================================

    [HttpGet("audit-logs")]
    [Authorize(Policy = Permissions.AuditView)]
    public async Task<ActionResult<ApiResponse<object>>> Audit(
        [FromQuery] string? action,
        [FromQuery] Guid? userId,
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        ValidatePage(
            pageNumber,
            pageSize);

        ValidateOptionalDateRange(
            from,
            to);

        var query = db.AuditLogs
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(action))
        {
            var normalizedAction =
                action.Trim();

            query = query.Where(
                x =>
                    x.Action ==
                    normalizedAction);
        }

        if (userId.HasValue)
        {
            query = query.Where(
                x =>
                    x.UserId ==
                    userId.Value);
        }

        if (from.HasValue)
        {
            query = query.Where(
                x =>
                    x.CreatedAtUtc >=
                    from.Value);
        }

        if (to.HasValue)
        {
            query = query.Where(
                x =>
                    x.CreatedAtUtc <=
                    to.Value);
        }

        var total =
            await query.CountAsync(
                cancellationToken);

        var entities =
            await query
                .OrderByDescending(
                    x => x.CreatedAtUtc)
                .Skip(
                    (pageNumber - 1) *
                    pageSize)
                .Take(pageSize)
                .ToListAsync(
                    cancellationToken);

        var items =
            entities
                .Select(x => (object)new
                {
                    x.Id,

                    x.UserId,

                    x.Action,

                    x.EntityName,
                    x.EntityId,

                    x.OldValuesJson,
                    x.NewValuesJson,

                    x.IpAddress,
                    x.UserAgent,

                    x.CorrelationId,

                    x.CreatedAtUtc
                })
                .ToList();

        var result =
            PagedResult<object>.Create(
                items,
                pageNumber,
                pageSize,
                total);

        return Success<object>(
            result,
            "Audit logs retrieved successfully.");
    }

    // =========================================================
    // SYSTEM LOGS
    // =========================================================

    [HttpGet("system-logs")]
    [Authorize(Policy = Permissions.SystemLogsView)]
    public async Task<ActionResult<ApiResponse<object>>> SystemLogs(
        [FromQuery] string? level,
        [FromQuery] string? traceId,
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        ValidatePage(
            pageNumber,
            pageSize);

        ValidateOptionalDateRange(
            from,
            to);

        var query = db.SystemLogs
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(level))
        {
            if (!Enum.TryParse<SystemLogLevel>(
                    level,
                    ignoreCase: true,
                    out var parsedLevel))
            {
                throw new ArgumentException(
                    $"Invalid system log level '{level}'.",
                    nameof(level));
            }

            query = query.Where(
                x =>
                    x.Level ==
                    parsedLevel);
        }

        if (!string.IsNullOrWhiteSpace(traceId))
        {
            var normalizedTraceId =
                traceId.Trim();

            query = query.Where(
                x =>
                    x.TraceId ==
                    normalizedTraceId);
        }

        if (from.HasValue)
        {
            query = query.Where(
                x =>
                    x.OccurredAtUtc >=
                    from.Value);
        }

        if (to.HasValue)
        {
            query = query.Where(
                x =>
                    x.OccurredAtUtc <=
                    to.Value);
        }

        var total =
            await query.CountAsync(
                cancellationToken);

        var entities =
            await query
                .OrderByDescending(
                    x => x.OccurredAtUtc)
                .Skip(
                    (pageNumber - 1) *
                    pageSize)
                .Take(pageSize)
                .ToListAsync(
                    cancellationToken);

        var items =
            entities
                .Select(x => (object)new
                {
                    x.Id,

                    Level =
                        x.Level.ToString(),

                    x.Category,
                    x.Message,

                    x.Exception,

                    x.TraceId,

                    x.RequestPath,
                    x.RequestMethod,
                    x.StatusCode,

                    x.OccurredAtUtc
                })
                .ToList();

        var result =
            PagedResult<object>.Create(
                items,
                pageNumber,
                pageSize,
                total);

        return Success<object>(
            result,
            "System logs retrieved successfully.");
    }

    // =========================================================
    // VALIDATION
    // =========================================================

    private static void ValidatePage(
        int pageNumber,
        int pageSize)
    {
        if (pageNumber < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pageNumber),
                "Page number must be greater than zero.");
        }

        if (pageSize is < 1 or > 100)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pageSize),
                "Page size must be between 1 and 100.");
        }
    }

    private static void ValidateDateRange(
        DateTimeOffset from,
        DateTimeOffset to)
    {
        if (to < from)
        {
            throw new ArgumentException(
                "The 'to' date cannot be earlier than the 'from' date.");
        }
    }

    private static void ValidateOptionalDateRange(
        DateTimeOffset? from,
        DateTimeOffset? to)
    {
        if (
            from.HasValue &&
            to.HasValue &&
            to.Value < from.Value)
        {
            throw new ArgumentException(
                "The 'to' date cannot be earlier than the 'from' date.");
        }
    }
}