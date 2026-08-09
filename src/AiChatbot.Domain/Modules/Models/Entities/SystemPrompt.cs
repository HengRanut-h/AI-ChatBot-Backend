using AiChatbot.Domain.Common.Entities;

namespace AiChatbot.Domain.Modules.Models.Entities;

public sealed class SystemPrompt : AuditableEntity
{
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public string Content { get; private set; } = string.Empty;
    public string Category { get; private set; } = "General";
    public bool IsDefault { get; private set; }
    public bool IsActive { get; private set; } = true;
    public Guid? CreatedByUserId { get; private set; }
    private SystemPrompt() { }
    public static SystemPrompt Create(string name, string content, Guid? userId = null, bool isDefault = false) => new() { Name = name.Trim(), Content = content, CreatedByUserId = userId, IsDefault = isDefault };
    public void Update(string name, string content, string category, string? description) { Name = name.Trim(); Content = content; Category = category.Trim(); Description = description?.Trim(); MarkUpdated(); }
    public void SetDefault(bool value) { IsDefault = value; MarkUpdated(); }
    public void SetActive(bool value) { IsActive = value; MarkUpdated(); }
}
