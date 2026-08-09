namespace AiChatbot.Domain.Modules.Identity.Entities;

public sealed class UserRole
{
    public Guid UserId { get; private set; }
    public User User { get; private set; } = null!;
    public Guid RoleId { get; private set; }
    public Role Role { get; private set; } = null!;
    public DateTimeOffset AssignedAtUtc { get; private set; } = DateTimeOffset.UtcNow;
    public Guid? AssignedByUserId { get; private set; }
    private UserRole() { }
    public UserRole(Guid userId, Guid roleId, Guid? assignedByUserId = null) { UserId = userId; RoleId = roleId; AssignedByUserId = assignedByUserId; }
}
