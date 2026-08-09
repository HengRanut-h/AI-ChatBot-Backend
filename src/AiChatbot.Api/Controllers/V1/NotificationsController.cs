using AiChatbot.Api.Extensions;

using AiChatbot.Application.Common.Exceptions;
using AiChatbot.Application.Common.Models;

using AiChatbot.Persistence;

using Asp.Versioning;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AiChatbot.Api.Controllers.V1;

[ApiVersion(1.0)]
[Authorize]
[Route("api/v{version:apiVersion}/notifications")]
public sealed class NotificationsController(
    ApplicationDbContext db)
    : ApiControllerBase
{
    // =========================================================
    // GET NOTIFICATIONS
    // =========================================================

    [HttpGet]
    public async Task<ActionResult<ApiResponse<object>>> GetAll(
        [FromQuery] bool? isRead,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        ValidatePagination(
            pageNumber,
            pageSize);

        var userId =
            User.GetUserId();

        var query =
            db.Notifications
                .AsNoTracking()
                .Where(
                    x => x.UserId == userId);

        // -----------------------------------------------------
        // Read / unread filter
        // -----------------------------------------------------

        if (isRead.HasValue)
        {
            query =
                query.Where(
                    x =>
                        x.IsRead ==
                        isRead.Value);
        }

        // -----------------------------------------------------
        // Newest first
        // -----------------------------------------------------

        query =
            query.OrderByDescending(
                x => x.CreatedAtUtc);

        // -----------------------------------------------------
        // Total records
        // -----------------------------------------------------

        var total =
            await query.CountAsync(
                cancellationToken);

        // -----------------------------------------------------
        // Page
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

        // -----------------------------------------------------
        // Response items
        //
        // Materialize first, then map.
        // This also avoids potential enum/string translation
        // problems if Type is an enum.
        // -----------------------------------------------------

        var items =
            entities
                .Select(
                    x => (object)new
                    {
                        x.Id,
                        x.Title,
                        x.Message,

                        type =
                            x.Type.ToString(),

                        x.ActionUrl,
                        x.IsRead,
                        x.ReadAtUtc,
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
            "Notifications retrieved successfully.");
    }

    // =========================================================
    // MARK ONE NOTIFICATION AS READ
    // =========================================================

    [HttpPatch("{id:guid}/read")]
    public async Task<ActionResult<ApiResponse<object>>> Read(
        Guid id,
        CancellationToken cancellationToken)
    {
        var userId =
            User.GetUserId();

        var item =
            await db.Notifications
                .FirstOrDefaultAsync(
                    x =>
                        x.Id == id &&
                        x.UserId == userId,
                    cancellationToken)
            ?? throw new NotFoundException(
                "Notification was not found.");

        // Idempotent:
        // if already read, no need to change it again.
        if (!item.IsRead)
        {
            item.MarkRead();

            await db.SaveChangesAsync(
                cancellationToken);
        }

        return Success<object>(
            new
            {
                item.Id,
                item.IsRead,
                item.ReadAtUtc
            },
            "Notification marked as read.");
    }

    // =========================================================
    // MARK ALL NOTIFICATIONS AS READ
    // =========================================================

    [HttpPatch("read-all")]
    public async Task<ActionResult<ApiResponse<object>>> ReadAll(
        CancellationToken cancellationToken)
    {
        var userId =
            User.GetUserId();

        var items =
            await db.Notifications
                .Where(
                    x =>
                        x.UserId == userId &&
                        !x.IsRead)
                .ToListAsync(
                    cancellationToken);

        foreach (var item in items)
        {
            item.MarkRead();
        }

        if (items.Count > 0)
        {
            await db.SaveChangesAsync(
                cancellationToken);
        }

        return Success<object>(
            new
            {
                updated = items.Count
            },
            items.Count > 0
                ? "All unread notifications were marked as read."
                : "There were no unread notifications.");
    }

    // =========================================================
    // PAGINATION VALIDATION
    // =========================================================

    private static void ValidatePagination(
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
}