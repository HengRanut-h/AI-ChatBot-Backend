using AiChatbot.Domain.Common.Entities;
namespace AiChatbot.Domain.Modules.Administration.Entities;
public sealed class FeatureFlag : AuditableEntity
{
    public string Key { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public bool IsEnabled { get; private set; }
    public string ConfigurationJson { get; private set; } = "{}";
    public Guid? UpdatedByUserId { get; private set; }
    private FeatureFlag() { }
    public static FeatureFlag Create(string key, string name, bool enabled = false, string? description = null) => new() { Key = key.Trim(), Name = name.Trim(), IsEnabled = enabled, Description = description };
    public void Update(bool enabled, string configurationJson, Guid? userId) { IsEnabled = enabled; ConfigurationJson = string.IsNullOrWhiteSpace(configurationJson) ? "{}" : configurationJson; UpdatedByUserId = userId; MarkUpdated(userId); }
}
