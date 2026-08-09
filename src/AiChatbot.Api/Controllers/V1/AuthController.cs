using System.Security.Cryptography;
using System.Text;

using AiChatbot.Api.Extensions;
using AiChatbot.Api.Services;

using AiChatbot.Application.Abstractions.Authentication;
using AiChatbot.Application.Common.Exceptions;
using AiChatbot.Application.Common.Models;
using AiChatbot.Application.Contracts.Authentication;

using AiChatbot.Domain.Modules.Identity.Entities;
using AiChatbot.Domain.Modules.Identity.Enums;

using AiChatbot.Persistence;

using Asp.Versioning;

using FluentValidation;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

using UserEntity =
    AiChatbot.Domain.Modules.Identity.Entities.User;

namespace AiChatbot.Api.Controllers.V1;

[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/auth")]
public sealed class AuthController(
    ApplicationDbContext db,
    IPasswordService passwords,
    ITokenService tokens,
    IValidator<RegisterRequest> registerValidator,
    IValidator<LoginRequest> loginValidator,
    FeatureGate features)
    : ApiControllerBase
{
    // =========================================================
    // REGISTER
    // =========================================================

    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<
        ActionResult<ApiResponse<AuthSessionResponse>>> Register(
        RegisterRequest request,
        CancellationToken cancellationToken)
    {
        // -----------------------------------------------------
        // Feature flag
        // -----------------------------------------------------

        await features.EnsureEnabledAsync(
            "AllowRegistration",
            cancellationToken);

        // -----------------------------------------------------
        // Validate request
        // -----------------------------------------------------

        await registerValidator.ValidateAndThrowAsync(
            request,
            cancellationToken);

        var normalizedEmail =
            request.Email
                .Trim()
                .ToUpperInvariant();

        // -----------------------------------------------------
        // Check duplicate email
        // -----------------------------------------------------

        var emailExists =
            await db.Users
                .IgnoreQueryFilters()
                .AnyAsync(
                    x =>
                        x.NormalizedEmail ==
                        normalizedEmail,
                    cancellationToken);

        if (emailExists)
        {
            throw new ConflictException(
                "An account with this email already exists.");
        }

        // -----------------------------------------------------
        // Get default USER role
        // -----------------------------------------------------

        var defaultRole =
            await db.Roles
                .FirstOrDefaultAsync(
                    x =>
                        x.NormalizedName == "USER" &&
                        x.IsActive,
                    cancellationToken)
            ?? throw new InvalidOperationException(
                "Default USER role is not configured.");

        // -----------------------------------------------------
        // Transaction
        // -----------------------------------------------------

        await using var transaction =
            await db.Database.BeginTransactionAsync(
                cancellationToken);

        try
        {
            // -------------------------------------------------
            // Create user
            // -------------------------------------------------

            var user =
                UserEntity.Create(
                    request.FirstName,
                    request.LastName,
                    request.Email,
                    "temporary");

            var passwordHash =
                passwords.Hash(
                    user,
                    request.Password);

            user.SetPasswordHash(
                passwordHash);

            db.Users.Add(
                user);

            // -------------------------------------------------
            // Assign USER role
            // -------------------------------------------------

            db.UserRoles.Add(
                new UserRole(
                    user.Id,
                    defaultRole.Id,
                    user.Id));

            await db.SaveChangesAsync(
                cancellationToken);

            // -------------------------------------------------
            // Create login session
            // -------------------------------------------------

            var session =
                await CreateSessionAsync(
                    user,
                    cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);

            return CreatedSuccess(
                session,
                "Registration completed successfully.");
        }
        catch
        {
            await transaction.RollbackAsync(
                cancellationToken);

            throw;
        }
    }

    // =========================================================
    // LOGIN
    // =========================================================

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<
        ActionResult<ApiResponse<AuthSessionResponse>>> Login(
        LoginRequest request,
        CancellationToken cancellationToken)
    {
        await loginValidator.ValidateAndThrowAsync(
            request,
            cancellationToken);

        var normalizedEmail =
            request.Email
                .Trim()
                .ToUpperInvariant();

        // -----------------------------------------------------
        // Find user
        // -----------------------------------------------------

        var user =
            await db.Users
                .FirstOrDefaultAsync(
                    x =>
                        x.NormalizedEmail ==
                        normalizedEmail,
                    cancellationToken)
            ?? throw new UnauthorizedException(
                "Invalid email or password.");

        // -----------------------------------------------------
        // Check lockout
        // -----------------------------------------------------

        if (user.LockoutEndAtUtc >
            DateTimeOffset.UtcNow)
        {
            throw new UnauthorizedException(
                "Account is temporarily locked.");
        }

        // -----------------------------------------------------
        // Verify password
        // -----------------------------------------------------

        var passwordValid =
            passwords.Verify(
                user,
                user.PasswordHash,
                request.Password);

        if (!passwordValid)
        {
            user.MarkLoginFailure();

            await db.SaveChangesAsync(
                cancellationToken);

            throw new UnauthorizedException(
                "Invalid email or password.");
        }

        // -----------------------------------------------------
        // Check account status
        // -----------------------------------------------------

        if (user.Status is
            UserStatus.Suspended or
            UserStatus.Disabled)
        {
            throw new ForbiddenException(
                "This account is not active.");
        }

        // -----------------------------------------------------
        // Login success
        // -----------------------------------------------------

        user.MarkLoginSuccess();

        // Do NOT automatically call user.Activate().
        // Authentication success and administrative activation
        // should remain separate concepts.

        await db.SaveChangesAsync(
            cancellationToken);

        var session =
            await CreateSessionAsync(
                user,
                cancellationToken);

        return Success(
            session,
            "Login completed successfully.");
    }

    // =========================================================
    // REFRESH TOKEN
    // =========================================================

    [HttpPost("refresh-token")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<
        ActionResult<ApiResponse<AuthSessionResponse>>> Refresh(
        RefreshRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(
                request.RefreshToken))
        {
            throw new ValidationException(
                "Refresh token is required.");
        }

        var tokenHash =
            tokens.HashRefreshToken(
                request.RefreshToken);

        var current =
            await db.RefreshTokens
                .Include(x => x.User)
                .FirstOrDefaultAsync(
                    x =>
                        x.TokenHash ==
                        tokenHash,
                    cancellationToken)
            ?? throw new UnauthorizedException(
                "Refresh token is invalid.");

        // -----------------------------------------------------
        // Validate refresh token
        // -----------------------------------------------------

        if (!current.IsActive)
        {
            throw new UnauthorizedException(
                "Refresh token has expired or was revoked.");
        }

        // -----------------------------------------------------
        // Validate user status
        // -----------------------------------------------------

        if (current.User.Status is
            UserStatus.Suspended or
            UserStatus.Disabled)
        {
            throw new ForbiddenException(
                "This account is not active.");
        }

        if (current.User.LockoutEndAtUtc >
            DateTimeOffset.UtcNow)
        {
            throw new ForbiddenException(
                "This account is temporarily locked.");
        }

        // -----------------------------------------------------
        // Load roles and permissions
        // -----------------------------------------------------

        var roles =
            await GetRolesAsync(
                current.UserId,
                cancellationToken);

        var permissions =
            await GetPermissionsAsync(
                current.UserId,
                cancellationToken);

        // -----------------------------------------------------
        // New access token
        // -----------------------------------------------------

        var access =
            tokens.CreateAccessToken(
                current.User,
                roles,
                permissions);

        // -----------------------------------------------------
        // Rotate refresh token
        // -----------------------------------------------------

        var refresh =
            tokens.CreateRefreshToken();

        var replacement =
            RefreshToken.Create(
                current.UserId,
                refresh.TokenHash,
                refresh.ExpiresAtUtc,
                ClientIp(),
                Request.Headers.UserAgent.ToString());

        db.RefreshTokens.Add(
            replacement);

        current.Revoke(
            ClientIp(),
            replacement.Id);

        await db.SaveChangesAsync(
            cancellationToken);

        var result =
            new AuthSessionResponse(
                ToUser(
                    current.User,
                    roles,
                    permissions),
                access.Token,
                access.ExpiresAtUtc,
                refresh.RawToken,
                refresh.ExpiresAtUtc);

        return Success(
            result,
            "Token refreshed successfully.");
    }

    // =========================================================
    // LOGOUT
    // =========================================================

    [HttpPost("logout")]
    [Authorize]
    public async Task<
        ActionResult<ApiResponse<object>>> Logout(
        RefreshRequest request,
        CancellationToken cancellationToken)
    {
        var userId =
            User.GetUserId();

        if (string.IsNullOrWhiteSpace(
                request.RefreshToken))
        {
            throw new ValidationException(
                "Refresh token is required.");
        }

        var tokenHash =
            tokens.HashRefreshToken(
                request.RefreshToken);

        var token =
            await db.RefreshTokens
                .FirstOrDefaultAsync(
                    x =>
                        x.UserId == userId &&
                        x.TokenHash ==
                        tokenHash,
                    cancellationToken);

        // Logout remains idempotent:
        // token may already be revoked/not found.

        if (token is not null &&
            token.IsActive)
        {
            token.Revoke(
                ClientIp());

            await db.SaveChangesAsync(
                cancellationToken);
        }

        return Success<object>(
            new { },
            "Logged out successfully.");
    }

    // =========================================================
    // LOGOUT ALL
    // =========================================================

    [HttpPost("logout-all")]
    [Authorize]
    public async Task<
        ActionResult<ApiResponse<object>>> LogoutAll(
        CancellationToken cancellationToken)
    {
        var userId =
            User.GetUserId();

        var now =
            DateTimeOffset.UtcNow;

        var activeSessions =
            await db.RefreshTokens
                .Where(
                    x =>
                        x.UserId == userId &&
                        x.RevokedAtUtc == null &&
                        x.ExpiresAtUtc > now)
                .ToListAsync(
                    cancellationToken);

        foreach (var session in activeSessions)
        {
            session.Revoke(
                ClientIp());
        }

        await db.SaveChangesAsync(
            cancellationToken);

        return Success<object>(
            new
            {
                revoked =
                    activeSessions.Count
            },
            "All sessions were revoked.");
    }

    // =========================================================
    // FORGOT PASSWORD
    // =========================================================

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<
        ActionResult<ApiResponse<object>>> ForgotPassword(
        ForgotPasswordRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(
                request.Email))
        {
            throw new ValidationException(
                "Email is required.");
        }

        var normalizedEmail =
            request.Email
                .Trim()
                .ToUpperInvariant();

        var user =
            await db.Users
                .FirstOrDefaultAsync(
                    x =>
                        x.NormalizedEmail ==
                        normalizedEmail,
                    cancellationToken);

        string? developmentToken = null;

        if (user is not null)
        {
            // -------------------------------------------------
            // Invalidate previous reset tokens
            // -------------------------------------------------

            var existingTokens =
                await db.UserActionTokens
                    .Where(
                        x =>
                            x.UserId ==
                            user.Id &&
                            x.Purpose ==
                            "PasswordReset" &&
                            x.UsedAtUtc == null)
                    .ToListAsync(
                        cancellationToken);

            foreach (var existingToken
                     in existingTokens)
            {
                existingToken.Use();
            }

            // -------------------------------------------------
            // Generate reset token
            // -------------------------------------------------

            var rawToken =
                Convert.ToBase64String(
                    RandomNumberGenerator
                        .GetBytes(48));

            var tokenHash =
                Hash(rawToken);

            var resetToken =
                UserActionToken.Create(
                    user.Id,
                    "PasswordReset",
                    tokenHash,
                    DateTimeOffset.UtcNow
                        .AddMinutes(30));

            db.UserActionTokens.Add(
                resetToken);

            await db.SaveChangesAsync(
                cancellationToken);

            // -------------------------------------------------
            // Development only
            // -------------------------------------------------

            if (HttpContext
                .RequestServices
                .GetRequiredService<IHostEnvironment>()
                .IsDevelopment())
            {
                developmentToken =
                    rawToken;
            }
        }

        // Never reveal whether account exists.

        return Success<object>(
            new
            {
                developmentToken
            },
            "If the account exists, a password reset request was created.");
    }

    // =========================================================
    // RESET PASSWORD
    // =========================================================

    [HttpPost("reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<
        ActionResult<ApiResponse<object>>> ResetPassword(
        ResetPasswordRequest request,
        CancellationToken cancellationToken)
    {
        ValidateNewPassword(
            request.NewPassword,
            request.ConfirmPassword);

        if (string.IsNullOrWhiteSpace(
                request.Token))
        {
            throw new ValidationException(
                "Password reset token is required.");
        }

        var tokenHash =
            Hash(
                request.Token);

        var action =
            await db.UserActionTokens
                .Include(x => x.User)
                .FirstOrDefaultAsync(
                    x =>
                        x.TokenHash ==
                        tokenHash &&
                        x.Purpose ==
                        "PasswordReset",
                    cancellationToken)
            ?? throw new UnauthorizedException(
                "Password reset token is invalid.");

        if (!action.IsActive)
        {
            throw new UnauthorizedException(
                "Password reset token has expired or was used.");
        }

        // -----------------------------------------------------
        // Update password
        // -----------------------------------------------------

        action.User.SetPasswordHash(
            passwords.Hash(
                action.User,
                request.NewPassword));

        action.Use();

        // -----------------------------------------------------
        // Revoke all sessions
        // -----------------------------------------------------

        var sessions =
            await db.RefreshTokens
                .Where(
                    x =>
                        x.UserId ==
                        action.UserId &&
                        x.RevokedAtUtc == null)
                .ToListAsync(
                    cancellationToken);

        foreach (var session in sessions)
        {
            session.Revoke(
                ClientIp());
        }

        await db.SaveChangesAsync(
            cancellationToken);

        return Success<object>(
            new
            {
                revokedSessions =
                    sessions.Count
            },
            "Password was reset successfully.");
    }

    // =========================================================
    // REQUEST EMAIL VERIFICATION
    // =========================================================

    [HttpPost("request-email-verification")]
    [Authorize]
    [EnableRateLimiting("auth")]
    public async Task<
        ActionResult<ApiResponse<object>>>
        RequestEmailVerification(
            CancellationToken cancellationToken)
    {
        var userId =
            User.GetUserId();

        var user =
            await db.Users
                .FirstOrDefaultAsync(
                    x => x.Id == userId,
                    cancellationToken)
            ?? throw new NotFoundException(
                "User was not found.");

        // -----------------------------------------------------
        // Already verified
        // -----------------------------------------------------

        if (user.EmailVerifiedAtUtc.HasValue)
        {
            return Success<object>(
                new { },
                "Email is already verified.");
        }

        // -----------------------------------------------------
        // Invalidate old verification tokens
        // -----------------------------------------------------

        var existingTokens =
            await db.UserActionTokens
                .Where(
                    x =>
                        x.UserId == userId &&
                        x.Purpose ==
                        "EmailVerification" &&
                        x.UsedAtUtc == null)
                .ToListAsync(
                    cancellationToken);

        foreach (var existing
                 in existingTokens)
        {
            existing.Use();
        }

        // -----------------------------------------------------
        // Generate verification token
        // -----------------------------------------------------

        var rawToken =
            Convert.ToBase64String(
                RandomNumberGenerator
                    .GetBytes(48));

        var tokenHash =
            Hash(
                rawToken);

        var verificationToken =
            UserActionToken.Create(
                userId,
                "EmailVerification",
                tokenHash,
                DateTimeOffset.UtcNow
                    .AddHours(24));

        db.UserActionTokens.Add(
            verificationToken);

        await db.SaveChangesAsync(
            cancellationToken);

        // -----------------------------------------------------
        // Development only token
        // -----------------------------------------------------

        string? developmentToken =
            HttpContext
                .RequestServices
                .GetRequiredService<IHostEnvironment>()
                .IsDevelopment()
                ? rawToken
                : null;

        return Success<object>(
            new
            {
                developmentToken
            },
            "Email verification request was created.");
    }

    // =========================================================
    // VERIFY EMAIL
    // =========================================================

    [HttpPost("verify-email")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<
        ActionResult<ApiResponse<object>>> VerifyEmail(
        VerifyEmailRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(
                request.Token))
        {
            throw new ValidationException(
                "Verification token is required.");
        }

        var tokenHash =
            Hash(
                request.Token);

        var action =
            await db.UserActionTokens
                .Include(x => x.User)
                .FirstOrDefaultAsync(
                    x =>
                        x.TokenHash ==
                        tokenHash &&
                        x.Purpose ==
                        "EmailVerification",
                    cancellationToken)
            ?? throw new UnauthorizedException(
                "Email verification token is invalid.");

        if (!action.IsActive)
        {
            throw new UnauthorizedException(
                "Email verification token has expired or was used.");
        }

        // -----------------------------------------------------
        // Verify
        // -----------------------------------------------------

        action.User.VerifyEmail();

        action.Use();

        await db.SaveChangesAsync(
            cancellationToken);

        return Success<object>(
            new
            {
                action.UserId,
                action.User.EmailVerifiedAtUtc
            },
            "Email verified successfully.");
    }

    // =========================================================
    // CHANGE PASSWORD
    // =========================================================

    [HttpPost("change-password")]
    [Authorize]
    [EnableRateLimiting("auth")]
    public async Task<
        ActionResult<ApiResponse<object>>> ChangePassword(
        ChangePasswordRequest request,
        CancellationToken cancellationToken)
    {
        var userId =
            User.GetUserId();

        var user =
            await db.Users
                .FirstOrDefaultAsync(
                    x => x.Id == userId,
                    cancellationToken)
            ?? throw new NotFoundException(
                "User was not found.");

        // -----------------------------------------------------
        // Verify current password
        // -----------------------------------------------------

        var currentPasswordCorrect =
            passwords.Verify(
                user,
                user.PasswordHash,
                request.CurrentPassword);

        if (!currentPasswordCorrect)
        {
            throw new UnauthorizedException(
                "Current password is incorrect.");
        }

        // -----------------------------------------------------
        // Validate new password
        // -----------------------------------------------------

        ValidateNewPassword(
            request.NewPassword,
            request.ConfirmPassword);

        // -----------------------------------------------------
        // Prevent same password
        // -----------------------------------------------------

        var samePassword =
            passwords.Verify(
                user,
                user.PasswordHash,
                request.NewPassword);

        if (samePassword)
        {
            throw new ValidationException(
                "New password must be different from the current password.");
        }

        // -----------------------------------------------------
        // Update password
        // -----------------------------------------------------

        user.SetPasswordHash(
            passwords.Hash(
                user,
                request.NewPassword));

        user.MarkUpdated(
            userId);

        // -----------------------------------------------------
        // Revoke refresh sessions
        // -----------------------------------------------------

        var sessions =
            await db.RefreshTokens
                .Where(
                    x =>
                        x.UserId == userId &&
                        x.RevokedAtUtc == null)
                .ToListAsync(
                    cancellationToken);

        foreach (var session in sessions)
        {
            session.Revoke(
                ClientIp());
        }

        await db.SaveChangesAsync(
            cancellationToken);

        return Success<object>(
            new
            {
                revokedSessions =
                    sessions.Count
            },
            "Password changed successfully. Please sign in again.");
    }

    // =========================================================
    // CURRENT USER
    // =========================================================

    [HttpGet("me")]
    [Authorize]
    public async Task<
        ActionResult<ApiResponse<AuthUserResponse>>> Me(
        CancellationToken cancellationToken)
    {
        var userId =
            User.GetUserId();

        var user =
            await db.Users
                .FirstOrDefaultAsync(
                    x => x.Id == userId,
                    cancellationToken)
            ?? throw new NotFoundException(
                "User was not found.");

        var roles =
            await GetRolesAsync(
                userId,
                cancellationToken);

        var permissions =
            await GetPermissionsAsync(
                userId,
                cancellationToken);

        var response =
            ToUser(
                user,
                roles,
                permissions);

        return Success(
            response);
    }

    // =========================================================
    // GET SESSIONS
    // =========================================================

    [HttpGet("sessions")]
    [Authorize]
    public async Task<
        ActionResult<ApiResponse<object>>> Sessions(
        CancellationToken cancellationToken)
    {
        var userId =
            User.GetUserId();

        var sessions =
            await db.RefreshTokens
                .AsNoTracking()
                .Where(
                    x =>
                        x.UserId ==
                        userId)
                .OrderByDescending(
                    x => x.CreatedAtUtc)
                .Select(
                    x =>
                        new
                        {
                            x.Id,
                            x.CreatedAtUtc,
                            x.ExpiresAtUtc,
                            x.RevokedAtUtc,
                            x.CreatedByIp,
                            x.UserAgent,
                            x.IsActive
                        })
                .ToListAsync(
                    cancellationToken);

        return Success<object>(
            sessions,
            "Sessions retrieved successfully.");
    }

    // =========================================================
    // REVOKE SESSION
    // =========================================================

    [HttpDelete("sessions/{sessionId:guid}")]
    [Authorize]
    public async Task<
        ActionResult<ApiResponse<object>>> RevokeSession(
        Guid sessionId,
        CancellationToken cancellationToken)
    {
        if (sessionId == Guid.Empty)
        {
            throw new ArgumentException(
                "Session id cannot be empty.",
                nameof(sessionId));
        }

        var userId =
            User.GetUserId();

        var session =
            await db.RefreshTokens
                .FirstOrDefaultAsync(
                    x =>
                        x.Id == sessionId &&
                        x.UserId == userId,
                    cancellationToken)
            ?? throw new NotFoundException(
                "Session was not found.");

        if (session.IsActive)
        {
            session.Revoke(
                ClientIp());

            await db.SaveChangesAsync(
                cancellationToken);
        }

        return Success<object>(
            new
            {
                session.Id
            },
            "Session revoked successfully.");
    }

    // =========================================================
    // CREATE SESSION
    // =========================================================

    private async Task<AuthSessionResponse>
        CreateSessionAsync(
            UserEntity user,
            CancellationToken cancellationToken)
    {
        // -----------------------------------------------------
        // Roles
        // -----------------------------------------------------

        var roles =
            await GetRolesAsync(
                user.Id,
                cancellationToken);

        // -----------------------------------------------------
        // Permissions
        // -----------------------------------------------------

        var permissions =
            await GetPermissionsAsync(
                user.Id,
                cancellationToken);

        // -----------------------------------------------------
        // Access token
        // -----------------------------------------------------

        var access =
            tokens.CreateAccessToken(
                user,
                roles,
                permissions);

        // -----------------------------------------------------
        // Refresh token
        // -----------------------------------------------------

        var refresh =
            tokens.CreateRefreshToken();

        var refreshToken =
            RefreshToken.Create(
                user.Id,
                refresh.TokenHash,
                refresh.ExpiresAtUtc,
                ClientIp(),
                Request.Headers
                    .UserAgent
                    .ToString());

        db.RefreshTokens.Add(
            refreshToken);

        await db.SaveChangesAsync(
            cancellationToken);

        return new AuthSessionResponse(
            ToUser(
                user,
                roles,
                permissions),
            access.Token,
            access.ExpiresAtUtc,
            refresh.RawToken,
            refresh.ExpiresAtUtc);
    }

    // =========================================================
    // GET USER ROLES
    // =========================================================

    private async Task<List<string>>
        GetRolesAsync(
            Guid userId,
            CancellationToken cancellationToken)
    {
        return await db.UserRoles
            .AsNoTracking()
            .Where(
                x =>
                    x.UserId == userId &&
                    x.Role.IsActive)
            .Select(
                x =>
                    x.Role.Name)
            .Distinct()
            .OrderBy(
                x => x)
            .ToListAsync(
                cancellationToken);
    }

    // =========================================================
    // GET USER PERMISSIONS
    // =========================================================

    private async Task<List<string>>
        GetPermissionsAsync(
            Guid userId,
            CancellationToken cancellationToken)
    {
        return await db.UserRoles
            .AsNoTracking()

            // IMPORTANT:
            // inactive roles must not grant permissions
            .Where(
                x =>
                    x.UserId == userId &&
                    x.Role.IsActive)

            .SelectMany(
                x =>
                    x.Role
                        .RolePermissions)

            .Where(
                x =>
                    x.Permission.IsActive)

            .Select(
                x =>
                    x.Permission.Code)

            .Distinct()

            .OrderBy(
                x => x)

            .ToListAsync(
                cancellationToken);
    }

    // =========================================================
    // TO AUTH USER RESPONSE
    // =========================================================

    private static AuthUserResponse ToUser(
        UserEntity user,
        IReadOnlyList<string> roles,
        IReadOnlyList<string> permissions)
    {
        return new AuthUserResponse(
            user.Id,
            user.FirstName,
            user.LastName,
            user.DisplayName,
            user.Email,
            roles,
            permissions);
    }

    // =========================================================
    // PASSWORD VALIDATION
    // =========================================================

    private static void ValidateNewPassword(
        string newPassword,
        string confirmPassword)
    {
        if (string.IsNullOrWhiteSpace(
                newPassword))
        {
            throw new ValidationException(
                "New password is required.");
        }

        if (newPassword.Length < 8)
        {
            throw new ValidationException(
                "New password must contain at least 8 characters.");
        }

        if (newPassword !=
            confirmPassword)
        {
            throw new ValidationException(
                "Password confirmation does not match.");
        }
    }

    // =========================================================
    // CLIENT IP
    // =========================================================

    private string? ClientIp()
    {
        return HttpContext
            .Connection
            .RemoteIpAddress
            ?.ToString();
    }

    // =========================================================
    // HASH ACTION TOKEN
    // =========================================================

    private static string Hash(
        string raw)
    {
        var bytes =
            Encoding.UTF8.GetBytes(
                raw);

        var hash =
            SHA256.HashData(
                bytes);

        return Convert
            .ToHexString(hash)
            .ToLowerInvariant();
    }
}