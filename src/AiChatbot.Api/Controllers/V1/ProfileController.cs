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
[Route("api/v{version:apiVersion}/profile")]
public sealed class ProfileController(
    ApplicationDbContext db)
    : ApiControllerBase
{
    // =========================================================
    // GET CURRENT USER PROFILE
    // =========================================================

    [HttpGet]
    public async Task<ActionResult<ApiResponse<object>>> Get(
        CancellationToken cancellationToken)
    {
        var userId =
            User.GetUserId();

        var user =
            await db.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.Id == userId,
                    cancellationToken)
            ?? throw new NotFoundException(
                "User profile was not found.");

        return Success<object>(
            new
            {
                user.Id,
                user.FirstName,
                user.LastName,
                user.DisplayName,
                user.Email,
                user.ProfileImageUrl,

                status =
                    user.Status.ToString(),

                user.EmailVerifiedAtUtc,
                user.CreatedAtUtc
            },
            "Profile retrieved successfully.");
    }

    // =========================================================
    // UPDATE CURRENT USER PROFILE
    // =========================================================

    [HttpPut]
    public async Task<ActionResult<ApiResponse<object>>> Update(
        UpdateProfileRequest request,
        CancellationToken cancellationToken)
    {
        ValidateRequest(
            request);

        var userId =
            User.GetUserId();

        var user =
            await db.Users
                .FirstOrDefaultAsync(
                    x => x.Id == userId,
                    cancellationToken)
            ?? throw new NotFoundException(
                "User profile was not found.");

        // -----------------------------------------------------
        // Normalize input
        // -----------------------------------------------------

        var firstName =
            request.FirstName.Trim();

        var lastName =
            request.LastName.Trim();

        var displayName =
            request.DisplayName.Trim();

        var profileImageUrl =
            NormalizeOptional(
                request.ProfileImageUrl);

        // -----------------------------------------------------
        // Domain update
        // -----------------------------------------------------

        user.UpdateProfile(
            firstName,
            lastName,
            displayName,
            profileImageUrl);

        await db.SaveChangesAsync(
            cancellationToken);

        return Success<object>(
            new
            {
                user.Id,
                user.FirstName,
                user.LastName,
                user.DisplayName,
                user.Email,
                user.ProfileImageUrl,

                status =
                    user.Status.ToString(),

                user.EmailVerifiedAtUtc,
                user.CreatedAtUtc
            },
            "Profile updated successfully.");
    }

    // =========================================================
    // VALIDATION
    // =========================================================

    private static void ValidateRequest(
        UpdateProfileRequest request)
    {
        if (string.IsNullOrWhiteSpace(
                request.FirstName))
        {
            throw new ArgumentException(
                "First name is required.",
                nameof(request.FirstName));
        }

        if (string.IsNullOrWhiteSpace(
                request.LastName))
        {
            throw new ArgumentException(
                "Last name is required.",
                nameof(request.LastName));
        }

        if (string.IsNullOrWhiteSpace(
                request.DisplayName))
        {
            throw new ArgumentException(
                "Display name is required.",
                nameof(request.DisplayName));
        }
    }

    // =========================================================
    // NORMALIZE OPTIONAL STRING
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
    // REQUEST
    // =========================================================

    public sealed record UpdateProfileRequest(
        string FirstName,
        string LastName,
        string DisplayName,
        string? ProfileImageUrl);
}