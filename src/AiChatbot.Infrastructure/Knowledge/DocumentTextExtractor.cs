using AiChatbot.Application.Abstractions.Knowledge;
using AiChatbot.Application.Common.Exceptions;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using UglyToad.PdfPig;

namespace AiChatbot.Infrastructure.Knowledge;

public sealed class DocumentTextExtractor : IDocumentTextExtractor
{
    private static readonly HashSet<string> Allowed = new(StringComparer.OrdinalIgnoreCase) { ".txt", ".md", ".csv", ".json", ".jsonl", ".docx", ".pdf" };

    public Task<string> ExtractAsync(string fileName, string contentType, byte[] data, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (!Allowed.Contains(extension)) throw new DocumentProcessingException($"Unsupported document extension: {extension}");
        return Task.FromResult(extension switch
        {
            ".txt" or ".md" or ".csv" or ".json" or ".jsonl" => System.Text.Encoding.UTF8.GetString(data),
            ".docx" => ReadDocx(data),
            ".pdf" => ReadPdf(data),
            _ => throw new DocumentProcessingException("Unsupported document type.")
        });
    }

    private static string ReadDocx(byte[] data)
    {
        using var stream = new MemoryStream(data);
        using var doc = WordprocessingDocument.Open(stream, false);
        return doc.MainDocumentPart?.Document.Body?.InnerText ?? string.Empty;
    }

    private static string ReadPdf(byte[] data)
    {
        using var stream = new MemoryStream(data);
        using var pdf = PdfDocument.Open(stream);
        return string.Join(Environment.NewLine, pdf.GetPages().Select(page => page.Text));
    }
}
