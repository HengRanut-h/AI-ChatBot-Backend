using AiChatbot.Domain.Common.Entities;

namespace AiChatbot.Domain.Modules.Conversations.Entities;

public sealed class MessageAttachment : BaseEntity
{
    public Guid MessageId { get; private set; }
    public Message Message { get; private set; } = null!;
    public Guid UploadedByUserId { get; private set; }
    public string OriginalFileName { get; private set; } = string.Empty;
    public string StoredFileName { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = string.Empty;
    public string FileExtension { get; private set; } = string.Empty;
    public long FileSize { get; private set; }
    public string FileHash { get; private set; } = string.Empty;
    public byte[] BinaryData { get; private set; } = [];
    public string StorageType { get; private set; } = "MySQL";
    public string UploadStatus { get; private set; } = "Completed";
    public DateTimeOffset CreatedAtUtc { get; private set; } = DateTimeOffset.UtcNow;
    private MessageAttachment() { }
    public static MessageAttachment Create(Guid messageId, Guid userId, string fileName, string contentType, byte[] data, string hash)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        return new MessageAttachment { MessageId = messageId, UploadedByUserId = userId, OriginalFileName = fileName, StoredFileName = $"{Guid.NewGuid():N}{extension}", ContentType = contentType, FileExtension = extension, FileSize = data.LongLength, BinaryData = data, FileHash = hash };
    }
}
