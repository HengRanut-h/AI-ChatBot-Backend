using AiChatbot.Domain.Common.Entities;
using AiChatbot.Domain.Modules.Models.Enums;

namespace AiChatbot.Domain.Modules.Models.Entities;

public sealed class AiModel : AuditableEntity
{
    public string Name { get; private set; } = string.Empty;
    public string Slug { get; private set; } = string.Empty;
    public AiModelProvider Provider { get; private set; }
    public string ModelType { get; private set; } = "Chat";
    public string? Description { get; private set; }
    public string Version { get; private set; } = "1.0";
    public int ContextWindow { get; private set; } = 4096;
    public int MaximumOutputTokens { get; private set; } = 1024;
    public decimal DefaultTemperature { get; private set; } = 0.7m;
    public decimal MinimumTemperature { get; private set; }
    public decimal MaximumTemperature { get; private set; } = 2m;
    public bool SupportsStreaming { get; private set; } = true;
    public bool SupportsTools { get; private set; }
    public bool SupportsImages { get; private set; }
    public bool SupportsDocuments { get; private set; } = true;
    public bool SupportsEmbeddings { get; private set; }
    public bool IsDefault { get; private set; }
    public bool IsPublic { get; private set; } = true;
    public bool IsActive { get; private set; } = true;
    public AiModelStatus Status { get; private set; } = AiModelStatus.Ready;
    public Guid? CreatedByUserId { get; private set; }
    public ICollection<ModelVersion> Versions { get; private set; } = new List<ModelVersion>();
    public ICollection<ModelConfiguration> Configurations { get; private set; } = new List<ModelConfiguration>();

    private AiModel() { }
    public static AiModel Create(string name, string slug, AiModelProvider provider, Guid? userId = null) => new()
    { Name = name.Trim(), Slug = slug.Trim().ToLowerInvariant(), Provider = provider, CreatedByUserId = userId, Status = AiModelStatus.Ready };
    public void Update(string name, string? description, int contextWindow, int maximumOutputTokens, decimal defaultTemperature, bool isPublic)
    { Name = name.Trim(); Description = description?.Trim(); ContextWindow = contextWindow; MaximumOutputTokens = maximumOutputTokens; DefaultTemperature = defaultTemperature; IsPublic = isPublic; MarkUpdated(); }
    public void Activate() { IsActive = true; Status = AiModelStatus.Active; MarkUpdated(); }
    public void Deactivate() { IsActive = false; Status = AiModelStatus.Inactive; IsDefault = false; MarkUpdated(); }
    public void SetDefault(bool value) { IsDefault = value; if (value) Activate(); MarkUpdated(); }
}
