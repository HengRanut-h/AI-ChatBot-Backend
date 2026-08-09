using AiChatbot.Domain.Common.Entities;
using AiChatbot.Domain.Modules.Knowledge.Enums;

namespace AiChatbot.Domain.Modules.Knowledge.Entities;

public sealed class KnowledgeBase : AuditableEntity
{
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public Guid OwnerUserId { get; private set; }
    public string Visibility { get; private set; } = "Private";
    public KnowledgeBaseStatus Status { get; private set; } = KnowledgeBaseStatus.Active;
    public Guid? EmbeddingModelId { get; private set; }
    public ICollection<KnowledgeDocument> Documents { get; private set; } = new List<KnowledgeDocument>();
    private KnowledgeBase() { }
    public static KnowledgeBase Create(string name, Guid ownerUserId, string? description = null) => new() { Name = name.Trim(), OwnerUserId = ownerUserId, Description = description?.Trim() };
    public void Update(string name, string? description, string visibility) { Name = name.Trim(); Description = description?.Trim(); Visibility = visibility.Trim(); MarkUpdated(OwnerUserId); }
}
