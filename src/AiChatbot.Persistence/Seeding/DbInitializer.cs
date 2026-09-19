using AiChatbot.Application.Abstractions.Authentication;
using AiChatbot.Application.Common.Security;

using AiChatbot.Domain.Modules.Administration.Entities;
using AiChatbot.Domain.Modules.Identity.Entities;
using AiChatbot.Domain.Modules.Models.Entities;
using AiChatbot.Domain.Modules.Models.Enums;

using Microsoft.EntityFrameworkCore;

namespace AiChatbot.Persistence.Seeding;

public sealed class DbInitializer(
    ApplicationDbContext db,
    IPasswordService passwordService,
    KnowledgeBaseSeeder knowledgeBaseSeeder)
{
    // =========================================================
    // INITIALIZE DATABASE
    // =========================================================

    public async Task InitializeAsync(
        CancellationToken cancellationToken = default)
    {
        // -----------------------------------------------------
        // DATABASE MIGRATIONS
        // -----------------------------------------------------

        await db.Database.MigrateAsync(
            cancellationToken);

        // -----------------------------------------------------
        // PERMISSIONS
        // -----------------------------------------------------

        await SeedPermissionsAsync(
            cancellationToken);

        // -----------------------------------------------------
        // ROLES + ADMIN USER
        // -----------------------------------------------------

        await SeedRolesAndAdminAsync(
            cancellationToken);

        // -----------------------------------------------------
        // DEFAULT SYSTEM DATA
        // -----------------------------------------------------

        await SeedDefaultsAsync(
            cancellationToken);

        // -----------------------------------------------------
        // KNOWLEDGE BASES
        // -----------------------------------------------------
        //
        // Must run after SeedRolesAndAdminAsync because
        // KnowledgeBase requires an OwnerUserId.
        //
        // The KnowledgeBaseSeeder is idempotent, so starting
        // the application multiple times will not create
        // duplicate knowledge bases.
        // -----------------------------------------------------

        await knowledgeBaseSeeder.SeedAsync(
            cancellationToken);
    }

    // =========================================================
    // PERMISSIONS
    // =========================================================

    private async Task SeedPermissionsAsync(
        CancellationToken ct)
    {
        var existing =
            await db.Permissions
                .Select(
                    x =>
                        x.Code)
                .ToListAsync(
                    ct);

        foreach (
            var code in Permissions.All.Except(
                existing,
                StringComparer.OrdinalIgnoreCase))
        {
            var module =
                code.Split('.')[0];

            db.Permissions.Add(
                Permission.Create(
                    code,
                    ToTitle(code),
                    module));
        }

        await db.SaveChangesAsync(
            ct);
    }

    // =========================================================
    // ROLES + ADMIN
    // =========================================================

    private async Task SeedRolesAndAdminAsync(
        CancellationToken ct)
    {
        // -----------------------------------------------------
        // ADMIN ROLE
        // -----------------------------------------------------

        var adminRole =
            await db.Roles
                .Include(
                    x =>
                        x.RolePermissions)
                .FirstOrDefaultAsync(
                    x =>
                        x.NormalizedName ==
                        "ADMIN",
                    ct);

        if (adminRole is null)
        {
            adminRole =
                Role.Create(
                    "Admin",
                    "System administrator",
                    true);

            db.Roles.Add(
                adminRole);

            await db.SaveChangesAsync(
                ct);
        }

        // -----------------------------------------------------
        // USER ROLE
        // -----------------------------------------------------

        var userRole =
            await db.Roles
                .FirstOrDefaultAsync(
                    x =>
                        x.NormalizedName ==
                        "USER",
                    ct);

        if (userRole is null)
        {
            userRole =
                Role.Create(
                    "User",
                    "Standard chatbot user",
                    true);

            db.Roles.Add(
                userRole);

            await db.SaveChangesAsync(
                ct);
        }

        // -----------------------------------------------------
        // ADMIN PERMISSIONS
        // -----------------------------------------------------

        var allPermissions =
            await db.Permissions
                .ToListAsync(
                    ct);

        var existingPermissionIds =
            await db.RolePermissions
                .Where(
                    x =>
                        x.RoleId ==
                        adminRole.Id)
                .Select(
                    x =>
                        x.PermissionId)
                .ToListAsync(
                    ct);

        foreach (
            var permission in allPermissions.Where(
                x =>
                    !existingPermissionIds.Contains(
                        x.Id)))
        {
            db.RolePermissions.Add(
                new RolePermission(
                    adminRole.Id,
                    permission.Id));
        }

        // -----------------------------------------------------
        // ADMIN USER
        // -----------------------------------------------------

        const string adminEmail =
            "admin@aichatbot.local";

        var admin =
            await db.Users
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    x =>
                        x.NormalizedEmail ==
                        adminEmail.ToUpperInvariant(),
                    ct);

        if (admin is null)
        {
            admin =
                User.Create(
                    "System",
                    "Administrator",
                    adminEmail,
                    "temporary");

            admin.SetPasswordHash(
                passwordService.Hash(
                    admin,
                    "ChangeMe123!"));

            admin.VerifyEmail();

            db.Users.Add(
                admin);

            await db.SaveChangesAsync(
                ct);
        }

        // -----------------------------------------------------
        // ADMIN USER ROLE
        // -----------------------------------------------------

        var adminHasRole =
            await db.UserRoles
                .AnyAsync(
                    x =>
                        x.UserId ==
                        admin.Id
                        &&
                        x.RoleId ==
                        adminRole.Id,
                    ct);

        if (!adminHasRole)
        {
            db.UserRoles.Add(
                new UserRole(
                    admin.Id,
                    adminRole.Id,
                    admin.Id));
        }

        await db.SaveChangesAsync(
            ct);
    }

    // =========================================================
    // DEFAULT DATA
    // =========================================================

    private async Task SeedDefaultsAsync(
        CancellationToken ct)
    {
        // -----------------------------------------------------
        // AI MODELS
        // -----------------------------------------------------

        await SeedAiModelsAsync(
            ct);

        // -----------------------------------------------------
        // FEATURE FLAGS
        // -----------------------------------------------------

        var flags =
            new (
                string Key,
                string Name,
                bool Enabled
            )[]
            {
                (
                    "AllowRegistration",
                    "Allow registration",
                    true
                ),

                (
                    "AllowFileUploads",
                    "Allow file uploads",
                    true
                ),

                (
                    "AllowModelUploads",
                    "Allow model uploads",
                    true
                ),

                (
                    "AllowModelTraining",
                    "Allow model training",
                    true
                ),

                (
                    "AllowPublicConversationSharing",
                    "Allow public sharing",
                    true
                ),

                (
                    "AllowDocumentChat",
                    "Allow document chat",
                    true
                ),

                (
                    "AllowMessageRegeneration",
                    "Allow message regeneration",
                    true
                ),

                (
                    "MaintenanceMode",
                    "Maintenance mode",
                    false
                )
            };

        var existingFlags =
            await db.FeatureFlags
                .Select(
                    x =>
                        x.Key)
                .ToListAsync(
                    ct);

        foreach (
            var flag in flags.Where(
                x =>
                    !existingFlags.Contains(
                        x.Key)))
        {
            db.FeatureFlags.Add(
                FeatureFlag.Create(
                    flag.Key,
                    flag.Name,
                    flag.Enabled));
        }

        // -----------------------------------------------------
        // SYSTEM SETTINGS
        // -----------------------------------------------------

        var maximumMessageLengthExists =
            await db.SystemSettings
                .AnyAsync(
                    x =>
                        x.Key ==
                        "Chat.MaximumMessageLength",
                    ct);

        if (!maximumMessageLengthExists)
        {
            db.SystemSettings.Add(
                SystemSetting.Create(
                    "Chat.MaximumMessageLength",
                    "20000",
                    "Chat",
                    "Integer"));
        }

        // -----------------------------------------------------
        // SYSTEM PROMPT
        // -----------------------------------------------------

        var hasSystemPrompt =
            await db.SystemPrompts
                .AnyAsync(
                    ct);

        if (!hasSystemPrompt)
        {
            db.SystemPrompts.Add(
                SystemPrompt.Create(
                    "Default Assistant",

                    """
                    You are a helpful general-purpose AI assistant.
                    Answer user questions clearly, accurately, safely, and naturally.
                    Understand the user's intent directly from their message.
                    If you are uncertain about something, say so rather than inventing information.
                    """,

                    null,
                    true));
        }

        await db.SaveChangesAsync(
            ct);
    }

    // =========================================================
    // AI MODELS
    // =========================================================

    private async Task SeedAiModelsAsync(
        CancellationToken ct)
    {
        // =====================================================
        // 1. MOCK MODEL
        // =====================================================

        var mockExists =
            await db.AiModels
                .IgnoreQueryFilters()
                .AnyAsync(
                    x =>
                        x.Slug ==
                        "mock-model",
                    ct);

        if (!mockExists)
        {
            var mock =
                AiModel.Create(
                    "Mock Model",
                    "mock-model",
                    AiModelProvider.Mock);

            mock.SetDefault(
                false);

            db.AiModels.Add(
                mock);
        }

        // =====================================================
        // 2. QWEN3 4B
        // =====================================================

        var qwen3Exists =
            await db.AiModels
                .IgnoreQueryFilters()
                .AnyAsync(
                    x =>
                        x.Slug ==
                        "qwen3-4b",
                    ct);

        if (!qwen3Exists)
        {
            var qwen3 =
                AiModel.Create(
                    "Qwen3 4B",
                    "qwen3-4b",
                    AiModelProvider.Local);

            qwen3.SetDefault(
                true);

            db.AiModels.Add(
                qwen3);
        }

        await db.SaveChangesAsync(
            ct);
    }

    // =========================================================
    // HELPERS
    // =========================================================

    private static string ToTitle(
        string code)
    {
        return string.Join(
            ' ',
            code
                .Split(
                    '.',
                    StringSplitOptions.RemoveEmptyEntries)
                .Select(
                    x =>
                        char.ToUpperInvariant(
                            x[0])
                        +
                        x[1..]));
    }
}