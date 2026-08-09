namespace AiChatbot.Application.Abstractions.Knowledge;
public interface IDocumentTextExtractor
{
    Task<string> ExtractAsync(string fileName, string contentType, byte[] data, CancellationToken cancellationToken);
}
