using AiChatbot.Domain.Common.Entities;

namespace AiChatbot.Domain.Modules.Identity.Entities;

public sealed class Permission : BaseEntity
{
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string Module { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public bool IsActive { get; private set; } = true;
    public ICollection<RolePermission> RolePermissions { get; private set; } = new List<RolePermission>();
    private Permission() { }
    public static Permission Create(string code, string name, string module, string? description = null) => new()
    { Code = code.Trim().ToLowerInvariant(), Name = name.Trim(), Module = module.Trim(), Description = description?.Trim() };
}
