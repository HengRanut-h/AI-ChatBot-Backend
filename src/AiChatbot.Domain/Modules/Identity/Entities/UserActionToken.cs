using AiChatbot.Domain.Common.Entities;

namespace AiChatbot.Domain.Modules.Identity.Entities;

public sealed class UserActionToken : BaseEntity
{
    public Guid UserId { get; private set; }
    public User User { get; private set; } = null!;
    public string Purpose { get; private set; } = string.Empty;
    public string TokenHash { get; private set; } = string.Empty;
    public DateTimeOffset ExpiresAtUtc { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? UsedAtUtc { get; private set; }
    public bool IsActive => UsedAtUtc is null && ExpiresAtUtc > DateTimeOffset.UtcNow;
    private UserActionToken() { }
    public static UserActionToken Create(Guid userId, string purpose, string tokenHash, DateTimeOffset expiresAtUtc) => new() { UserId = userId, Purpose = purpose, TokenHash = tokenHash, ExpiresAtUtc = expiresAtUtc };
    public void Use() => UsedAtUtc = DateTimeOffset.UtcNow;
}
