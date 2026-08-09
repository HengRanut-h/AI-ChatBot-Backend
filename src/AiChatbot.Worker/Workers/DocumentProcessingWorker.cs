using System.Text.Json;
using System.Text.RegularExpressions;
using AiChatbot.Application.Abstractions.Knowledge;
using AiChatbot.Domain.Modules.Administration.Entities;
using AiChatbot.Domain.Modules.Knowledge.Entities;
using AiChatbot.Domain.Modules.Knowledge.Enums;
using AiChatbot.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AiChatbot.Worker.Workers;

public sealed class DocumentProcessingWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<DocumentProcessingWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessOneAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Document processing worker iteration failed.");
            }

            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
        }
    }

    private async Task ProcessOneAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var extractor = scope.ServiceProvider.GetRequiredService<IDocumentTextExtractor>();
        var embeddingService = scope.ServiceProvider.GetRequiredService<IEmbeddingService>();

        var document = await db.KnowledgeDocuments
            .FirstOrDefaultAsync(
                x => x.ProcessingStatus == DocumentProcessingStatus.Pending,
                cancellationToken);

        if (document is null)
            return;

        document.BeginProcessing();
        await db.SaveChangesAsync(cancellationToken);

        try
        {
            var oldChunks = await db.DocumentChunks
                .Where(x => x.KnowledgeDocumentId == document.Id)
                .ToListAsync(cancellationToken);

            if (oldChunks.Count > 0)
            {
                db.DocumentChunks.RemoveRange(oldChunks);
                await db.SaveChangesAsync(cancellationToken);
            }

            var rawText = await extractor.ExtractAsync(
                document.OriginalFileName,
                document.ContentType,
                document.BinaryData,
                cancellationToken);

            var normalizedText = NormalizeText(rawText);
            if (string.IsNullOrWhiteSpace(normalizedText))
                throw new InvalidOperationException("No readable text could be extracted from the document.");

            var chunks = Split(normalizedText, maximumCharacters: 1500, overlap: 200);
            if (chunks.Count == 0)
                throw new InvalidOperationException("Document chunking produced no usable content.");

            for (var index = 0; index < chunks.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var value = chunks[index];
                var chunk = DocumentChunk.Create(
                    document.Id,
                    index,
                    value.Content,
                    value.Start,
                    value.End,
                    EstimateTokens(value.Content));

                db.DocumentChunks.Add(chunk);

                var vector = await embeddingService.GenerateAsync(value.Content, cancellationToken);
                db.Embeddings.Add(Embedding.Create(
                    chunk.Id,
                    vector.Length,
                    JsonSerializer.Serialize(vector)));
            }

            document.CompleteProcessing(normalizedText, chunks.Count);
            db.Notifications.Add(Notification.Create(
                document.UploadedByUserId,
                "Document processing completed",
                $"{document.Title} is ready for knowledge-base search.",
                "DocumentProcessing",
                $"/knowledge-bases/{document.KnowledgeBaseId}/documents/{document.Id}"));

            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation(
                "Processed knowledge document {DocumentId} into {ChunkCount} chunks.",
                document.Id,
                chunks.Count);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            var message = exception.Message.Length > 4000
                ? exception.Message[..4000]
                : exception.Message;

            document.FailProcessing(message);
            await db.SaveChangesAsync(CancellationToken.None);
            logger.LogError(exception, "Failed to process knowledge document {DocumentId}.", document.Id);
        }
    }

    private static string NormalizeText(string value)
    {
        var text = Regex.Replace(value, @"[ \t]+", " ");
        text = Regex.Replace(text, @"(\r?\n){3,}", Environment.NewLine + Environment.NewLine);
        return text.Trim();
    }

    private static List<TextChunk> Split(string text, int maximumCharacters, int overlap)
    {
        if (maximumCharacters <= 0)
            throw new ArgumentOutOfRangeException(nameof(maximumCharacters));
        if (overlap < 0 || overlap >= maximumCharacters)
            throw new ArgumentOutOfRangeException(nameof(overlap));

        var results = new List<TextChunk>();
        if (string.IsNullOrWhiteSpace(text))
            return results;

        var start = 0;
        while (start < text.Length)
        {
            var length = Math.Min(maximumCharacters, text.Length - start);
            var end = start + length;

            if (end < text.Length)
            {
                var searchLength = end - start;
                var candidate = text.LastIndexOfAny(
                    new[] { '\n', '.', '!', '?', ' ' },
                    end - 1,
                    searchLength);

                if (candidate > start + maximumCharacters / 2)
                    end = candidate + 1;
            }

            var content = text[start..end].Trim();
            if (!string.IsNullOrWhiteSpace(content))
                results.Add(new TextChunk(content, start, end));

            if (end >= text.Length)
                break;

            start = Math.Max(start + 1, end - overlap);
        }

        return results;
    }

    private static int EstimateTokens(string value) =>
        Math.Max(1, value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length);

    private sealed record TextChunk(string Content, int Start, int End);
}
