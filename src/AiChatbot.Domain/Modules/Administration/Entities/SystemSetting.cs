using AiChatbot.Domain.Common.Entities;
namespace AiChatbot.Domain.Modules.Administration.Entities;
public sealed class SystemSetting : AuditableEntity
{
    public string Key { get; private set; } = string.Empty;
    public string Group { get; private set; } = "General";
    public string Value { get; private set; } = string.Empty;
    public string ValueType { get; private set; } = "String";
    public string? Description { get; private set; }
    public bool IsSecret { get; private set; }
    private SystemSetting() { }
    public static SystemSetting Create(string key, string value, string group = "General", string valueType = "String", bool secret = false) => new() { Key = key.Trim(), Value = value, Group = group.Trim(), ValueType = valueType.Trim(), IsSecret = secret };
    public void SetValue(string value, Guid? userId) { Value = value; MarkUpdated(userId); }
}
