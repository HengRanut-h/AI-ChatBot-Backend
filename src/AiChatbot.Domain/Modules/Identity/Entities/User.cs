using AiChatbot.Domain.Common.Entities;
using AiChatbot.Domain.Modules.Identity.Enums;

namespace AiChatbot.Domain.Modules.Identity.Entities;

public sealed class User : AuditableEntity
{
    public string FirstName { get; private set; } = string.Empty;
    public string LastName { get; private set; } = string.Empty;
    public string DisplayName { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string NormalizedEmail { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public string? ProfileImageUrl { get; private set; }
    public UserStatus Status { get; private set; } = UserStatus.PendingVerification;
    public DateTimeOffset? EmailVerifiedAtUtc { get; private set; }
    public DateTimeOffset? LastLoginAtUtc { get; private set; }
    public int FailedLoginAttempts { get; private set; }
    public DateTimeOffset? LockoutEndAtUtc { get; private set; }

    public ICollection<UserRole> UserRoles { get; private set; } = new List<UserRole>();
    public ICollection<RefreshToken> RefreshTokens { get; private set; } = new List<RefreshToken>();

    private User() { }

    public static User Create(string firstName, string lastName, string email, string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(firstName)) throw new ArgumentException("First name is required.", nameof(firstName));
        if (string.IsNullOrWhiteSpace(lastName)) throw new ArgumentException("Last name is required.", nameof(lastName));
        if (string.IsNullOrWhiteSpace(email)) throw new ArgumentException("Email is required.", nameof(email));
        if (string.IsNullOrWhiteSpace(passwordHash)) throw new ArgumentException("Password hash is required.", nameof(passwordHash));

        return new User
        {
            FirstName = firstName.Trim(),
            LastName = lastName.Trim(),
            DisplayName = $"{firstName.Trim()} {lastName.Trim()}",
            Email = email.Trim(),
            NormalizedEmail = email.Trim().ToUpperInvariant(),
            PasswordHash = passwordHash,
            Status = UserStatus.Active
        };
    }

    public void SetPasswordHash(string passwordHash) => PasswordHash = !string.IsNullOrWhiteSpace(passwordHash) ? passwordHash : throw new ArgumentException("Password hash is required.");
    public void MarkLoginSuccess() { LastLoginAtUtc = DateTimeOffset.UtcNow; FailedLoginAttempts = 0; LockoutEndAtUtc = null; }
    public void MarkLoginFailure(int lockAfter = 5, TimeSpan? lockDuration = null)
    {
        FailedLoginAttempts++;
        if (FailedLoginAttempts >= lockAfter)
        {
            LockoutEndAtUtc = DateTimeOffset.UtcNow.Add(lockDuration ?? TimeSpan.FromMinutes(15));
            Status = UserStatus.Locked;
        }
    }
    public void Activate() { Status = UserStatus.Active; LockoutEndAtUtc = null; FailedLoginAttempts = 0; MarkUpdated(); }
    public void Suspend() { Status = UserStatus.Suspended; MarkUpdated(); }
    public void Disable() { Status = UserStatus.Disabled; MarkUpdated(); }
    public void VerifyEmail() { EmailVerifiedAtUtc = DateTimeOffset.UtcNow; if (Status == UserStatus.PendingVerification) Status = UserStatus.Active; MarkUpdated(); }
    public void UpdateProfile(string firstName, string lastName, string displayName, string? profileImageUrl)
    {
        FirstName = firstName.Trim(); LastName = lastName.Trim(); DisplayName = displayName.Trim(); ProfileImageUrl = profileImageUrl; MarkUpdated();
    }
}
