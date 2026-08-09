using AiChatbot.Domain.Common.Entities;

namespace AiChatbot.Domain.Modules.Identity.Entities;

public sealed class Role : AuditableEntity
{
    public string Name { get; private set; } = string.Empty;
    public string NormalizedName { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public bool IsSystemRole { get; private set; }
    public bool IsActive { get; private set; } = true;
    public ICollection<UserRole> UserRoles { get; private set; } = new List<UserRole>();
    public ICollection<RolePermission> RolePermissions { get; private set; } = new List<RolePermission>();

    private Role() { }
    public static Role Create(string name, string? description = null, bool isSystemRole = false) => new()
    {
        Name = name.Trim(), NormalizedName = name.Trim().ToUpperInvariant(), Description = description?.Trim(), IsSystemRole = isSystemRole
    };
    public void Update(string name, string? description, bool active) { Name = name.Trim(); NormalizedName = name.Trim().ToUpperInvariant(); Description = description?.Trim(); IsActive = active; MarkUpdated(); }
}
