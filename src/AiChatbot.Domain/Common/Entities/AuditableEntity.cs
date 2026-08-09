namespace AiChatbot.Domain.Common.Entities;

public abstract class AuditableEntity : BaseEntity
{
    public DateTimeOffset CreatedAtUtc { get; private set; } = DateTimeOffset.UtcNow;
    public Guid? CreatedBy { get; private set; }
    public DateTimeOffset? UpdatedAtUtc { get; private set; }
    public Guid? UpdatedBy { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTimeOffset? DeletedAtUtc { get; private set; }
    public Guid? DeletedBy { get; private set; }

    protected AuditableEntity() { }
    protected AuditableEntity(Guid id) : base(id) { }

    public void MarkCreated(Guid? userId = null, DateTimeOffset? at = null)
    {
        CreatedAtUtc = at ?? DateTimeOffset.UtcNow;
        CreatedBy = userId;
    }

    public void MarkUpdated(Guid? userId = null, DateTimeOffset? at = null)
    {
        UpdatedAtUtc = at ?? DateTimeOffset.UtcNow;
        UpdatedBy = userId;
    }

    public void SoftDelete(Guid? userId = null, DateTimeOffset? at = null)
    {
        IsDeleted = true;
        DeletedAtUtc = at ?? DateTimeOffset.UtcNow;
        DeletedBy = userId;
    }

    public void Restore(Guid? userId = null)
    {
        IsDeleted = false;
        DeletedAtUtc = null;
        DeletedBy = null;
        MarkUpdated(userId);
    }
}
