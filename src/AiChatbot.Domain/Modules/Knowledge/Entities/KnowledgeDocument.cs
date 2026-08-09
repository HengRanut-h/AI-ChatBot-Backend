using AiChatbot.Domain.Common.Entities;
using AiChatbot.Domain.Modules.Knowledge.Enums;

namespace AiChatbot.Domain.Modules.Knowledge.Entities;

public sealed class KnowledgeDocument : BaseEntity
{
    public Guid KnowledgeBaseId { get; private set; }
    public KnowledgeBase KnowledgeBase { get; private set; } = null!;
    public Guid UploadedByUserId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string OriginalFileName { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = string.Empty;
    public string FileExtension { get; private set; } = string.Empty;
    public long FileSize { get; private set; }
    public string FileHash { get; private set; } = string.Empty;
    public byte[] BinaryData { get; private set; } = [];
    public string? ExtractedText { get; private set; }
    public DocumentProcessingStatus ProcessingStatus { get; private set; } = DocumentProcessingStatus.Pending;
    public string? ProcessingError { get; private set; }
    public int TotalChunks { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ProcessedAtUtc { get; private set; }
    public ICollection<DocumentChunk> Chunks { get; private set; } = new List<DocumentChunk>();
    private KnowledgeDocument() { }
    public static KnowledgeDocument Create(Guid kbId, Guid userId, string title, string fileName, string contentType, byte[] data, string hash) => new()
    { KnowledgeBaseId = kbId, UploadedByUserId = userId, Title = title.Trim(), OriginalFileName = fileName, ContentType = contentType, FileExtension = Path.GetExtension(fileName).ToLowerInvariant(), FileSize = data.LongLength, BinaryData = data, FileHash = hash.ToLowerInvariant() };
    public void BeginProcessing() { ProcessingStatus = DocumentProcessingStatus.Processing; ProcessingError = null; }
    public void CompleteProcessing(string text, int totalChunks) { ExtractedText = text; TotalChunks = totalChunks; ProcessingStatus = DocumentProcessingStatus.Completed; ProcessedAtUtc = DateTimeOffset.UtcNow; ProcessingError = null; }
    public void FailProcessing(string error) { ProcessingStatus = DocumentProcessingStatus.Failed; ProcessingError = error; ProcessedAtUtc = DateTimeOffset.UtcNow; }
    public void Requeue() { ProcessingStatus = DocumentProcessingStatus.Pending; ProcessingError = null; ExtractedText = null; ProcessedAtUtc = null; }
}
