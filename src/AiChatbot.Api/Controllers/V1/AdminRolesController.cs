using AiChatbot.Application.Common.Exceptions;
using AiChatbot.Application.Common.Models;
using AiChatbot.Application.Common.Security;
using AiChatbot.Domain.Modules.Identity.Entities;
using AiChatbot.Persistence;

using Asp.Versioning;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AiChatbot.Api.Controllers.V1;

[ApiVersion(1.0)]
[Authorize(Policy = Permissions.RolesManage)]
[Route("api/v{version:apiVersion}/admin")]
public sealed class AdminRolesController(
    ApplicationDbContext db)
    : ApiControllerBase
{
    // =========================================================
    // GET ROLES
    // =========================================================

    [HttpGet("roles")]
    public async Task<ActionResult<ApiResponse<object>>> Roles(
        CancellationToken cancellationToken)
    {
        var items = await db.Roles
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .Select(x => new
            {
                x.Id,
                x.Name,
                x.Description,
                x.IsSystemRole,
                x.IsActive,

                UserCount =
                    x.UserRoles.Count,

                Permissions =
                    x.RolePermissions
                        .Where(x => x.Permission.IsActive)
                        .OrderBy(x => x.Permission.Module)
                        .ThenBy(x => x.Permission.Code)
                        .Select(x => new
                        {
                            x.Permission.Id,
                            x.Permission.Code,
                            x.Permission.Name,
                            x.Permission.Module
                        })
                        .ToList()
            })
            .ToListAsync(cancellationToken);

        return Success<object>(
            items,
            "Roles retrieved successfully.");
    }

    // =========================================================
    // CREATE ROLE
    // =========================================================

    [HttpPost("roles")]
    public async Task<ActionResult<ApiResponse<object>>> Create(
        CreateRoleRequest request,
        CancellationToken cancellationToken)
    {
        ValidateRoleName(request.Name);

        var name =
            request.Name.Trim();

        var normalizedName =
            name.ToUpperInvariant();

        var exists = await db.Roles
            .AnyAsync(
                x =>
                    x.NormalizedName ==
                    normalizedName,
                cancellationToken);

        if (exists)
        {
            throw new ConflictException(
                "Role name already exists.");
        }

        var permissionIds =
            NormalizePermissionIds(
                request.PermissionIds);

        await ValidatePermissionsAsync(
            permissionIds,
            cancellationToken);

        await using var transaction =
            await db.Database.BeginTransactionAsync(
                cancellationToken);

        try
        {
            var role = Role.Create(
                name,
                NormalizeDescription(
                    request.Description));

            db.Roles.Add(role);

            // Save first in case Role.Id is database generated.
            await db.SaveChangesAsync(
                cancellationToken);

            await ReplacePermissionsAsync(
                role.Id,
                permissionIds,
                cancellationToken);

            await db.SaveChangesAsync(
                cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);

            return CreatedSuccess<object>(
                new
                {
                    role.Id,
                    role.Name,
                    role.Description,
                    role.IsActive,
                    role.IsSystemRole,

                    PermissionIds =
                        permissionIds
                },
                "Role created successfully.");
        }
        catch
        {
            await transaction.RollbackAsync(
                cancellationToken);

            throw;
        }
    }

    // =========================================================
    // UPDATE ROLE
    // =========================================================

    [HttpPut("roles/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> Update(
        Guid id,
        UpdateRoleRequest request,
        CancellationToken cancellationToken)
    {
        ValidateRoleName(request.Name);

        var role = await db.Roles
            .FirstOrDefaultAsync(
                x => x.Id == id,
                cancellationToken)
            ?? throw new NotFoundException(
                "Role was not found.");

        var name =
            request.Name.Trim();

        var normalizedName =
            name.ToUpperInvariant();

        var duplicateName =
            await db.Roles.AnyAsync(
                x =>
                    x.Id != id &&
                    x.NormalizedName ==
                    normalizedName,
                cancellationToken);

        if (duplicateName)
        {
            throw new ConflictException(
                "Another role already uses this name.");
        }

        var permissionIds =
            NormalizePermissionIds(
                request.PermissionIds);

        await ValidatePermissionsAsync(
            permissionIds,
            cancellationToken);

        role.Update(
            name,
            NormalizeDescription(
                request.Description),
            request.IsActive);

        await ReplacePermissionsAsync(
            role.Id,
            permissionIds,
            cancellationToken);

        await db.SaveChangesAsync(
            cancellationToken);

        return Success<object>(
            new
            {
                role.Id,
                role.Name,
                role.Description,
                role.IsActive,
                role.IsSystemRole,

                PermissionIds =
                    permissionIds
            },
            "Role updated successfully.");
    }

    // =========================================================
    // DELETE ROLE
    // =========================================================

    [HttpDelete("roles/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> Delete(
        Guid id,
        CancellationToken cancellationToken)
    {
        var role = await db.Roles
            .FirstOrDefaultAsync(
                x => x.Id == id,
                cancellationToken)
            ?? throw new NotFoundException(
                "Role was not found.");

        if (role.IsSystemRole)
        {
            throw new ConflictException(
                "System roles cannot be deleted.");
        }

        var assignedUserCount =
            await db.UserRoles
                .CountAsync(
                    x => x.RoleId == id,
                    cancellationToken);

        if (assignedUserCount > 0)
        {
            throw new ConflictException(
                $"Role cannot be deleted because it is assigned to {assignedUserCount} user(s).");
        }

        role.SoftDelete();

        await db.SaveChangesAsync(
            cancellationToken);

        return Success<object>(
            new
            {
                role.Id
            },
            "Role deleted successfully.");
    }

    // =========================================================
    // GET PERMISSIONS
    // =========================================================

    [HttpGet("permissions")]
    public async Task<ActionResult<ApiResponse<object>>> PermissionsList(
        CancellationToken cancellationToken)
    {
        var items = await db.Permissions
            .AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Module)
            .ThenBy(x => x.Code)
            .Select(x => new
            {
                x.Id,
                x.Code,
                x.Name,
                x.Module,
                x.Description
            })
            .ToListAsync(cancellationToken);

        return Success<object>(
            items,
            "Permissions retrieved successfully.");
    }

    // =========================================================
    // REPLACE ROLE PERMISSIONS
    // =========================================================

    private async Task ReplacePermissionsAsync(
        Guid roleId,
        IReadOnlyCollection<Guid> permissionIds,
        CancellationToken cancellationToken)
    {
        var currentPermissions =
            await db.RolePermissions
                .Where(x =>
                    x.RoleId == roleId)
                .ToListAsync(
                    cancellationToken);

        if (currentPermissions.Count > 0)
        {
            db.RolePermissions.RemoveRange(
                currentPermissions);
        }

        if (permissionIds.Count == 0)
        {
            return;
        }

        var rolePermissions =
            permissionIds
                .Select(permissionId =>
                    new RolePermission(
                        roleId,
                        permissionId))
                .ToList();

        db.RolePermissions.AddRange(
            rolePermissions);
    }

    // =========================================================
    // VALIDATE PERMISSIONS
    // =========================================================

    private async Task ValidatePermissionsAsync(
        IReadOnlyCollection<Guid> permissionIds,
        CancellationToken cancellationToken)
    {
        if (permissionIds.Count == 0)
        {
            return;
        }

        var foundIds =
            await db.Permissions
                .AsNoTracking()
                .Where(x =>
                    permissionIds.Contains(x.Id) &&
                    x.IsActive)
                .Select(x => x.Id)
                .ToListAsync(
                    cancellationToken);

        if (foundIds.Count != permissionIds.Count)
        {
            var missingIds =
                permissionIds
                    .Except(foundIds)
                    .ToList();

            throw new NotFoundException(
                $"One or more permissions were not found or are inactive. Missing count: {missingIds.Count}.");
        }
    }

    // =========================================================
    // HELPERS
    // =========================================================

    private static IReadOnlyCollection<Guid>
        NormalizePermissionIds(
            IReadOnlyList<Guid>? permissionIds)
    {
        if (permissionIds is null)
        {
            return [];
        }

        if (permissionIds.Any(
                x => x == Guid.Empty))
        {
            throw new ArgumentException(
                "Permission id cannot be empty.");
        }

        return permissionIds
            .Distinct()
            .ToList();
    }

    private static void ValidateRoleName(
        string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException(
                "Role name is required.");
        }

        var normalized =
            name.Trim();

        if (normalized.Length > 100)
        {
            throw new ArgumentException(
                "Role name cannot exceed 100 characters.");
        }
    }

    private static string? NormalizeDescription(
        string? description)
    {
        if (string.IsNullOrWhiteSpace(
                description))
        {
            return null;
        }

        var value =
            description.Trim();

        if (value.Length > 500)
        {
            throw new ArgumentException(
                "Role description cannot exceed 500 characters.");
        }

        return value;
    }

    // =========================================================
    // REQUEST MODELS
    // =========================================================

    public sealed record CreateRoleRequest(
        string Name,
        string? Description,
        IReadOnlyList<Guid> PermissionIds);

    public sealed record UpdateRoleRequest(
        string Name,
        string? Description,
        bool IsActive,
        IReadOnlyList<Guid> PermissionIds);
}