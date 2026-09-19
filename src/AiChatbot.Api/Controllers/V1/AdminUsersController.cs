using AiChatbot.Api.Extensions;
using AiChatbot.Application.Common.Exceptions;
using AiChatbot.Application.Common.Models;
using AiChatbot.Application.Common.Security;
using AiChatbot.Domain.Modules.Identity.Entities;
using AiChatbot.Domain.Modules.Identity.Enums;
using AiChatbot.Persistence;

using Asp.Versioning;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AiChatbot.Api.Controllers.V1;


// =========================================================
// ADMIN USERS CONTROLLER
// =========================================================

[ApiVersion(1.0)]
[Authorize]
[Route("api/v{version:apiVersion}/admin/users")]
public sealed class AdminUsersController(
    ApplicationDbContext db)
    : ApiControllerBase
{

    // =====================================================
    // GET USERS
    // =====================================================

    [HttpGet]
    [Authorize(
        Policy =
            Permissions.UsersView)]
    public async Task<
        ActionResult<ApiResponse<object>>>
        GetAll(
            [FromQuery] string? search,
            [FromQuery] UserStatus? status,
            [FromQuery] Guid? roleId,
            [FromQuery] int pageNumber = 1,
            [FromQuery] int pageSize = 20,
            CancellationToken cancellationToken = default)
    {
        ValidatePagination(
            pageNumber,
            pageSize);


        var query =
            db.Users
                .AsNoTracking()
                .AsQueryable();


        // =================================================
        // SEARCH
        // =================================================

        if (
            !string.IsNullOrWhiteSpace(
                search)
        )
        {
            var keyword =
                search.Trim();


            query =
                query.Where(
                    x =>
                        x.Email.Contains(
                            keyword)
                        ||
                        x.DisplayName.Contains(
                            keyword)
                        ||
                        x.FirstName.Contains(
                            keyword)
                        ||
                        x.LastName.Contains(
                            keyword));
        }


        // =================================================
        // STATUS
        // =================================================

        if (
            status.HasValue
        )
        {
            query =
                query.Where(
                    x =>
                        x.Status ==
                        status.Value);
        }


        // =================================================
        // ROLE
        // =================================================

        if (
            roleId.HasValue
        )
        {
            if (
                roleId.Value ==
                Guid.Empty
            )
            {
                throw new ArgumentException(
                    "Role id cannot be empty.",
                    nameof(roleId));
            }


            query =
                query.Where(
                    x =>
                        x.UserRoles.Any(
                            role =>
                                role.RoleId ==
                                roleId.Value));
        }


        // =================================================
        // TOTAL
        // =================================================

        var total =
            await query.CountAsync(
                cancellationToken);


        // =================================================
        // PAGINATION
        // =================================================

        var users =
            await query
                .OrderByDescending(
                    x =>
                        x.CreatedAtUtc)
                .Skip(
                    (pageNumber - 1)
                    *
                    pageSize)
                .Take(
                    pageSize)
                .Select(
                    x =>
                        new
                        {
                            x.Id,

                            x.FirstName,

                            x.LastName,

                            x.DisplayName,

                            x.Email,

                            Status =
                                x.Status
                                    .ToString(),

                            x.EmailVerifiedAtUtc,

                            x.LastLoginAtUtc,

                            x.FailedLoginAttempts,

                            x.LockoutEndAtUtc,

                            x.CreatedAtUtc,

                            Roles =
                                x.UserRoles
                                    .OrderBy(
                                        r =>
                                            r.Role.Name)
                                    .Select(
                                        r =>
                                            new
                                            {
                                                r.Role.Id,

                                                r.Role.Name
                                            })
                                    .ToList()
                        })
                .ToListAsync(
                    cancellationToken);


        // =================================================
        // RESPONSE
        // =================================================

        var result =
            PagedResult<object>
                .Create(
                    users
                        .Cast<object>()
                        .ToList(),
                    pageNumber,
                    pageSize,
                    total);


        return Success<object>(
            result,
            "Users retrieved successfully.");
    }


    // =====================================================
    // GET USER BY ID
    // =====================================================

    [HttpGet("{id:guid}")]
    [Authorize(
        Policy =
            Permissions.UsersView)]
    public async Task<
        ActionResult<ApiResponse<object>>>
        Get(
            Guid id,
            CancellationToken cancellationToken)
    {
        ValidateId(
            id,
            nameof(id));


        var user =
            await db.Users
                .AsNoTracking()
                .Where(
                    x =>
                        x.Id == id)
                .Select(
                    x =>
                        new
                        {
                            x.Id,

                            x.FirstName,

                            x.LastName,

                            x.DisplayName,

                            x.Email,

                            Status =
                                x.Status
                                    .ToString(),

                            x.EmailVerifiedAtUtc,

                            x.LastLoginAtUtc,

                            x.FailedLoginAttempts,

                            x.LockoutEndAtUtc,

                            x.CreatedAtUtc,

                            x.UpdatedAtUtc,

                            Roles =
                                x.UserRoles
                                    .OrderBy(
                                        r =>
                                            r.Role.Name)
                                    .Select(
                                        r =>
                                            new
                                            {
                                                r.Role.Id,

                                                r.Role.Name
                                            })
                                    .ToList()
                        })
                .FirstOrDefaultAsync(
                    cancellationToken);


        if (
            user is null
        )
        {
            throw new NotFoundException(
                "User was not found.");
        }


        return Success<object>(
            user,
            "User retrieved successfully.");
    }


    // =====================================================
    // CHANGE USER STATUS
    // =====================================================

    [HttpPatch("{id:guid}/status")]
    [Authorize(
        Policy =
            Permissions.UsersManage)]
    public async Task<
        ActionResult<ApiResponse<object>>>
        ChangeStatus(
            Guid id,
            [FromBody] ChangeStatusRequest request,
            CancellationToken cancellationToken)
    {
        ValidateId(
            id,
            nameof(id));


        // =================================================
        // PREVENT CHANGING OWN STATUS
        // =================================================

        var currentUserId =
            User.GetUserId();


        if (
            id ==
            currentUserId
        )
        {
            throw new ConflictException(
                "You cannot change the status of your own account.");
        }


        var user =
            await db.Users
                .FirstOrDefaultAsync(
                    x =>
                        x.Id == id,
                    cancellationToken)
            ??
            throw new NotFoundException(
                "User was not found.");


        // =================================================
        // PROTECT ADMINISTRATORS
        // =================================================

        if (
            await IsProtectedAdministratorAsync(
                id,
                cancellationToken)
        )
        {
            throw new ConflictException(
                "Administrator accounts cannot be disabled, suspended or locked.");
        }


        // =================================================
        // STATUS
        // =================================================

        switch (
            request.Status
        )
        {
            case UserStatus.Active:
            {
                user.Activate();

                break;
            }


            case UserStatus.Suspended:
            {
                user.Suspend();

                break;
            }


            case UserStatus.Disabled:
            {
                user.Disable();

                break;
            }


            case UserStatus.Locked:
            {
                var lockMinutes =
                    request.LockMinutes
                    ??
                    15;


                if (
                    lockMinutes
                    is < 1
                    or > 10_080
                )
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(
                            request.LockMinutes),
                        "Lock minutes must be between 1 and 10080.");
                }


                user.MarkLoginFailure(
                    1,
                    TimeSpan.FromMinutes(
                        lockMinutes));


                break;
            }


            default:
            {
                throw new ArgumentException(
                    $"Unsupported administrative status '{request.Status}'.",
                    nameof(
                        request.Status));
            }
        }


        await db.SaveChangesAsync(
            cancellationToken);


        return Success<object>(
            new
            {
                user.Id,

                Status =
                    user.Status
                        .ToString(),

                user.LockoutEndAtUtc
            },
            "User status updated successfully.");
    }


    // =====================================================
    // SET USER ROLES
    // =====================================================

    [HttpPut("{id:guid}/roles")]
    [Authorize(
        Policy =
            Permissions.UsersManage)]
    public async Task<
        ActionResult<ApiResponse<object>>>
        SetRoles(
            Guid id,
            [FromBody] SetRolesRequest request,
            CancellationToken cancellationToken)
    {
        ValidateId(
            id,
            nameof(id));


        var userExists =
            await db.Users.AnyAsync(
                x =>
                    x.Id == id,
                cancellationToken);


        if (
            !userExists
        )
        {
            throw new NotFoundException(
                "User was not found.");
        }


        // =================================================
        // PROTECT CURRENT ADMIN
        // =================================================

        var currentUserId =
            User.GetUserId();


        if (
            id ==
            currentUserId
        )
        {
            throw new ConflictException(
                "You cannot change your own roles.");
        }


        // =================================================
        // NORMALIZE
        // =================================================

        var roleIds =
            NormalizeRoleIds(
                request.RoleIds);


        // =================================================
        // VALIDATE ROLES
        // =================================================

        var validRoleIds =
            roleIds.Count ==
            0

                ? []

                : await db.Roles
                    .AsNoTracking()
                    .Where(
                        x =>
                            roleIds.Contains(
                                x.Id)
                            &&
                            x.IsActive)
                    .Select(
                        x =>
                            x.Id)
                    .ToListAsync(
                        cancellationToken);


        if (
            validRoleIds.Count !=
            roleIds.Count
        )
        {
            var missingRoleIds =
                roleIds
                    .Except(
                        validRoleIds)
                    .ToList();


            throw new NotFoundException(
                $"One or more roles were not found or are inactive. Missing count: {missingRoleIds.Count}.");
        }


        // =================================================
        // EXISTING ROLES
        // =================================================

        var currentRoles =
            await db.UserRoles
                .Where(
                    x =>
                        x.UserId == id)
                .ToListAsync(
                    cancellationToken);


        if (
            currentRoles.Count >
            0
        )
        {
            db.UserRoles.RemoveRange(
                currentRoles);
        }


        // =================================================
        // NEW ROLES
        // =================================================

        if (
            validRoleIds.Count >
            0
        )
        {
            var userRoles =
                validRoleIds
                    .Select(
                        roleId =>
                            new UserRole(
                                id,
                                roleId))
                    .ToList();


            db.UserRoles.AddRange(
                userRoles);
        }


        await db.SaveChangesAsync(
            cancellationToken);


        return Success<object>(
            new
            {
                UserId =
                    id,

                RoleIds =
                    validRoleIds
            },
            "User roles updated successfully.");
    }


    // =====================================================
    // DELETE USER ACCOUNT
    // =====================================================

    [HttpDelete("{id:guid}")]
    [Authorize(
        Policy =
            Permissions.UsersManage)]
    public async Task<
        ActionResult<ApiResponse<object>>>
        Delete(
            Guid id,
            CancellationToken cancellationToken)
    {
        ValidateId(
            id,
            nameof(id));


        // =================================================
        // CURRENT USER
        // =================================================

        var currentUserId =
            User.GetUserId();


        // =================================================
        // DO NOT DELETE YOURSELF
        // =================================================

        if (
            id ==
            currentUserId
        )
        {
            throw new ConflictException(
                "You cannot delete your own account.");
        }


        // =================================================
        // FIND USER
        // =================================================

        var user =
            await db.Users
                .FirstOrDefaultAsync(
                    x =>
                        x.Id == id,
                    cancellationToken)
            ??
            throw new NotFoundException(
                "User was not found.");


        // =================================================
        // PROTECT ADMIN ACCOUNTS
        // =================================================

        if (
            await IsProtectedAdministratorAsync(
                id,
                cancellationToken)
        )
        {
            throw new ConflictException(
                "Administrator accounts cannot be deleted.");
        }


        // =================================================
        // TRANSACTION
        // =================================================

        await using var transaction =
            await db.Database
                .BeginTransactionAsync(
                    cancellationToken);


        try
        {
            // =============================================
            // DISABLE ACCOUNT FIRST
            // =============================================

            user.Disable();


            // =============================================
            // REMOVE ROLE ASSIGNMENTS
            //
            // The Role still exists.
            // Only this user's role links are removed.
            // =============================================

            var userRoles =
                await db.UserRoles
                    .Where(
                        x =>
                            x.UserId == id)
                    .ToListAsync(
                        cancellationToken);


            if (
                userRoles.Count >
                0
            )
            {
                db.UserRoles.RemoveRange(
                    userRoles);
            }


            // =============================================
            // SOFT DELETE USER
            // =============================================

            var entry =
                db.Entry(
                    user);


            entry
                .Property<bool>(
                    "IsDeleted")
                .CurrentValue =
                    true;


            entry
                .Property<DateTimeOffset?>(
                    "DeletedAtUtc")
                .CurrentValue =
                    DateTimeOffset.UtcNow;


            entry
                .Property<Guid?>(
                    "DeletedBy")
                .CurrentValue =
                    currentUserId;


            // =============================================
            // SAVE
            // =============================================

            await db.SaveChangesAsync(
                cancellationToken);


            await transaction.CommitAsync(
                cancellationToken);


            return Success<object>(
                new
                {
                    user.Id
                },
                "User deleted successfully.");
        }
        catch
        {
            await transaction.RollbackAsync(
                cancellationToken);


            throw;
        }
    }


    // =====================================================
    // IS PROTECTED ADMINISTRATOR
    // =====================================================

    private async Task<bool>
        IsProtectedAdministratorAsync(
            Guid userId,
            CancellationToken cancellationToken)
    {
        return await db.UserRoles
            .AsNoTracking()
            .AnyAsync(
                x =>
                    x.UserId ==
                    userId
                    &&
                    (
                        x.Role.NormalizedName ==
                        "ADMIN"

                        ||

                        x.Role.NormalizedName ==
                        "ADMINISTRATOR"

                        ||

                        x.Role.NormalizedName ==
                        "SUPER_ADMIN"

                        ||

                        x.Role.NormalizedName ==
                        "SUPER-ADMIN"

                        ||

                        x.Role.NormalizedName ==
                        "SUPERADMIN"
                    ),
                cancellationToken);
    }


    // =====================================================
    // VALIDATE PAGINATION
    // =====================================================

    private static void
        ValidatePagination(
            int pageNumber,
            int pageSize)
    {
        if (
            pageNumber <
            1
        )
        {
            throw new ArgumentOutOfRangeException(
                nameof(
                    pageNumber),
                "Page number must be greater than zero.");
        }


        if (
            pageSize
            is < 1
            or > 100
        )
        {
            throw new ArgumentOutOfRangeException(
                nameof(
                    pageSize),
                "Page size must be between 1 and 100.");
        }
    }


    // =====================================================
    // VALIDATE ID
    // =====================================================

    private static void
        ValidateId(
            Guid id,
            string parameterName)
    {
        if (
            id ==
            Guid.Empty
        )
        {
            throw new ArgumentException(
                "Id cannot be empty.",
                parameterName);
        }
    }


    // =====================================================
    // NORMALIZE ROLE IDS
    // =====================================================

    private static IReadOnlyCollection<Guid>
        NormalizeRoleIds(
            IReadOnlyList<Guid>?
                roleIds)
    {
        if (
            roleIds is null
        )
        {
            return [];
        }


        if (
            roleIds.Any(
                x =>
                    x ==
                    Guid.Empty)
        )
        {
            throw new ArgumentException(
                "Role id cannot be empty.");
        }


        return roleIds
            .Distinct()
            .ToList();
    }


    // =====================================================
    // REQUESTS
    // =====================================================

    public sealed record
        ChangeStatusRequest(
            UserStatus Status,
            int? LockMinutes);


    public sealed record
        SetRolesRequest(
            IReadOnlyList<Guid>
                RoleIds);
}