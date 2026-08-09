using AiChatbot.Domain.Common.Entities;
using AiChatbot.Domain.Modules.Administration.Enums;
namespace AiChatbot.Domain.Modules.Administration.Entities;
public sealed class UserFeedback : AuditableEntity
{
    public Guid UserId { get; private set; }
    public Guid? ConversationId { get; private set; }
    public Guid? MessageId { get; private set; }
    public int? Rating { get; private set; }
    public FeedbackType Type { get; private set; }
    public FeedbackStatus Status { get; private set; } = FeedbackStatus.Open;
    public string? Comment { get; private set; }
    public string? AdministratorNote { get; private set; }
    public Guid? ReviewedByUserId { get; private set; }
    public DateTimeOffset? ReviewedAtUtc { get; private set; }
    private UserFeedback() { }
    public static UserFeedback Create(Guid userId, FeedbackType type, Guid? messageId = null, Guid? conversationId = null, int? rating = null, string? comment = null) => new() { UserId = userId, Type = type, MessageId = messageId, ConversationId = conversationId, Rating = rating, Comment = comment };
    public void Review(FeedbackStatus status, string? note, Guid reviewerId) { Status = status; AdministratorNote = note; ReviewedByUserId = reviewerId; ReviewedAtUtc = DateTimeOffset.UtcNow; MarkUpdated(reviewerId); }
}
