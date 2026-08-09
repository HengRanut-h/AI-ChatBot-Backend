using AiChatbot.Domain.Common.Entities;

namespace AiChatbot.Domain.Modules.Identity.Entities;

public sealed class RefreshToken : BaseEntity
{
    public Guid UserId { get; private set; }
    public User User { get; private set; } = null!;
    public string TokenHash { get; private set; } = string.Empty;
    public DateTimeOffset ExpiresAtUtc { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; } = DateTimeOffset.UtcNow;
    public string? CreatedByIp { get; private set; }
    public DateTimeOffset? RevokedAtUtc { get; private set; }
    public string? RevokedByIp { get; private set; }
    public Guid? ReplacedByTokenId { get; private set; }
    public string? UserAgent { get; private set; }
    public bool IsActive => RevokedAtUtc is null && ExpiresAtUtc > DateTimeOffset.UtcNow;
    private RefreshToken() { }
    public static RefreshToken Create(Guid userId, string tokenHash, DateTimeOffset expiresAtUtc, string? ip, string? userAgent) => new()
    { UserId = userId, TokenHash = tokenHash, ExpiresAtUtc = expiresAtUtc, CreatedByIp = ip, UserAgent = userAgent };
    public void Revoke(string? ip, Guid? replacementId = null) { if (RevokedAtUtc is not null) return; RevokedAtUtc = DateTimeOffset.UtcNow; RevokedByIp = ip; ReplacedByTokenId = replacementId; }
}
