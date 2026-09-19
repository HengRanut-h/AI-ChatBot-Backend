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
    ILogger<DocumentProcessingWorker> logger)
    : BackgroundService
{
    private static readonly TimeSpan PollingInterval =
        TimeSpan.FromSeconds(2);

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        logger.LogInformation(
            "Document processing worker started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessOneAsync(
                    stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(
                    exception,
                    "Document processing worker iteration failed.");
            }

            try
            {
                await Task.Delay(
                    PollingInterval,
                    stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }

        logger.LogInformation(
            "Document processing worker stopped.");
    }

    private async Task ProcessOneAsync(
        CancellationToken cancellationToken)
    {
        using var scope =
            scopeFactory.CreateScope();

        // =====================================================
        // Resolve DbContext first
        // =====================================================

        var db =
            scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

        // =====================================================
        // Find pending document
        // =====================================================

        var document =
            await db.KnowledgeDocuments
                .OrderBy(x => x.CreatedAtUtc)
                .FirstOrDefaultAsync(
                    x =>
                        x.ProcessingStatus ==
                        DocumentProcessingStatus.Pending,
                    cancellationToken);

        if (document is null)
        {
            return;
        }

        logger.LogInformation(
            "Found pending document {DocumentId}: {DocumentTitle}.",
            document.Id,
            document.Title);

        // =====================================================
        // Immediately mark Processing
        // =====================================================

        document.BeginProcessing();

        await db.SaveChangesAsync(
            cancellationToken);

        logger.LogInformation(
            "Document {DocumentId} changed from Pending to Processing.",
            document.Id);

        try
        {
            // =================================================
            // Resolve processing dependencies
            // =================================================

            logger.LogInformation(
                "Resolving document text extractor.");

            var extractor =
                scope.ServiceProvider
                    .GetRequiredService<
                        IDocumentTextExtractor>();

            logger.LogInformation(
                "IDocumentTextExtractor resolved.");

            logger.LogInformation(
                "Resolving embedding service.");

            var embeddingService =
                scope.ServiceProvider
                    .GetRequiredService<
                        IEmbeddingService>();

            logger.LogInformation(
                "IEmbeddingService resolved.");

            // =================================================
            // Transaction
            // =================================================

            await using var transaction =
                await db.Database.BeginTransactionAsync(
                    cancellationToken);

            try
            {
                // =============================================
                // Remove old chunks
                // =============================================

                logger.LogInformation(
                    "Removing old chunks for document {DocumentId}.",
                    document.Id);

                var oldChunks =
                    await db.DocumentChunks
                        .Where(x =>
                            x.KnowledgeDocumentId ==
                            document.Id)
                        .ToListAsync(
                            cancellationToken);

                if (oldChunks.Count > 0)
                {
                    db.DocumentChunks.RemoveRange(
                        oldChunks);

                    logger.LogInformation(
                        "Removed {ChunkCount} old chunks from document {DocumentId}.",
                        oldChunks.Count,
                        document.Id);
                }

                // =============================================
                // Extract text
                // =============================================

                logger.LogInformation(
                    "Extracting text from document {DocumentId}, file {FileName}.",
                    document.Id,
                    document.OriginalFileName);

                var rawText =
                    await extractor.ExtractAsync(
                        document.OriginalFileName,
                        document.ContentType,
                        document.BinaryData,
                        cancellationToken);

                logger.LogInformation(
                    "Extracted {CharacterCount} characters from document {DocumentId}.",
                    rawText?.Length ?? 0,
                    document.Id);

                if (string.IsNullOrWhiteSpace(
                        rawText))
                {
                    throw new InvalidOperationException(
                        "No readable text could be extracted from the document.");
                }

                // =============================================
                // Normalize
                // =============================================

                var normalizedText =
                    NormalizeText(
                        rawText);

                if (string.IsNullOrWhiteSpace(
                        normalizedText))
                {
                    throw new InvalidOperationException(
                        "The extracted document contains no usable text.");
                }

                logger.LogInformation(
                    "Normalized document {DocumentId}. Character count: {CharacterCount}.",
                    document.Id,
                    normalizedText.Length);

                // =============================================
                // Split into chunks
                // =============================================

                const int maximumCharacters =
                    1500;

                const int overlap =
                    200;

                var chunks =
                    Split(
                        normalizedText,
                        maximumCharacters,
                        overlap);

                if (chunks.Count == 0)
                {
                    throw new InvalidOperationException(
                        "Document chunking produced no usable content.");
                }

                logger.LogInformation(
                    "Document {DocumentId} was split into {ChunkCount} chunks.",
                    document.Id,
                    chunks.Count);

                // =============================================
                // Generate chunks + embeddings
                // =============================================

                for (
                    var index = 0;
                    index < chunks.Count;
                    index++)
                {
                    cancellationToken
                        .ThrowIfCancellationRequested();

                    var value =
                        chunks[index];

                    logger.LogInformation(
                        "Processing chunk {CurrentChunk}/{TotalChunks} for document {DocumentId}.",
                        index + 1,
                        chunks.Count,
                        document.Id);

                    // -----------------------------------------
                    // Create chunk
                    // -----------------------------------------

                    var chunk =
                        DocumentChunk.Create(
                            document.Id,
                            index,
                            value.Content,
                            value.Start,
                            value.End,
                            EstimateTokens(
                                value.Content));

                    db.DocumentChunks.Add(
                        chunk);

                    // -----------------------------------------
                    // Generate embedding
                    // -----------------------------------------

                    logger.LogInformation(
                        "Generating embedding for chunk {ChunkNumber}/{TotalChunks}.",
                        index + 1,
                        chunks.Count);

                    var vector =
                        await embeddingService
                            .GenerateAsync(
                                value.Content,
                                cancellationToken);

                    if (vector is null ||
                        vector.Length == 0)
                    {
                        throw new InvalidOperationException(
                            $"Embedding service returned an empty vector for chunk {index}.");
                    }

                    logger.LogInformation(
                        "Embedding generated for chunk {ChunkNumber}. Dimensions: {Dimensions}.",
                        index + 1,
                        vector.Length);

                    // -----------------------------------------
                    // Save embedding entity
                    // -----------------------------------------

                    var embedding =
                        Embedding.Create(
                            chunk.Id,
                            vector.Length,
                            JsonSerializer.Serialize(
                                vector));

                    db.Embeddings.Add(
                        embedding);
                }

                // =============================================
                // Complete document processing
                // =============================================

                document.CompleteProcessing(
                    normalizedText,
                    chunks.Count);

                // =============================================
                // Notification
                // =============================================

                db.Notifications.Add(
                    Notification.Create(
                        document.UploadedByUserId,
                        "Document processing completed",
                        $"{document.Title} is ready for knowledge-base search.",
                        "DocumentProcessing",
                        $"/knowledge-bases/{document.KnowledgeBaseId}/documents/{document.Id}"));

                // =============================================
                // Save everything
                // =============================================

                await db.SaveChangesAsync(
                    cancellationToken);

                // =============================================
                // Commit transaction
                // =============================================

                await transaction.CommitAsync(
                    cancellationToken);

                logger.LogInformation(
                    "Successfully processed knowledge document {DocumentId} into {ChunkCount} chunks.",
                    document.Id,
                    chunks.Count);
            }
            catch
            {
                await transaction.RollbackAsync(
                    CancellationToken.None);

                throw;
            }
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                "Document processing cancelled for document {DocumentId}.",
                document.Id);

            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Failed to process knowledge document {DocumentId}.",
                document.Id);

            // =================================================
            // Clear tracked chunk/embedding changes
            // =================================================

            db.ChangeTracker.Clear();

            // =================================================
            // Reload document
            // =================================================

            var failedDocument =
                await db.KnowledgeDocuments
                    .FirstOrDefaultAsync(
                        x => x.Id == document.Id,
                        CancellationToken.None);

            if (failedDocument is null)
            {
                logger.LogError(
                    "Unable to mark document {DocumentId} as failed because it no longer exists.",
                    document.Id);

                return;
            }

            // =================================================
            // Error message
            // =================================================

            var message =
                exception.Message;

            if (message.Length > 4000)
            {
                message =
                    message[..4000];
            }

            // =================================================
            // Mark Failed
            // =================================================

            failedDocument.FailProcessing(
                message);

            await db.SaveChangesAsync(
                CancellationToken.None);

            logger.LogError(
                "Document {DocumentId} marked as Failed. Reason: {ErrorMessage}",
                document.Id,
                message);
        }
    }

    // =========================================================
    // Normalize text
    // =========================================================

    private static string NormalizeText(
        string value)
    {
        if (string.IsNullOrWhiteSpace(
                value))
        {
            return string.Empty;
        }

        var text =
            Regex.Replace(
                value,
                @"[ \t]+",
                " ");

        text =
            Regex.Replace(
                text,
                @"(\r?\n){3,}",
                Environment.NewLine +
                Environment.NewLine);

        return text.Trim();
    }

    // =========================================================
    // Split document
    // =========================================================

    private static List<TextChunk> Split(
        string text,
        int maximumCharacters,
        int overlap)
    {
        if (maximumCharacters <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maximumCharacters),
                "Maximum characters must be greater than zero.");
        }

        if (overlap < 0 ||
            overlap >= maximumCharacters)
        {
            throw new ArgumentOutOfRangeException(
                nameof(overlap),
                "Overlap must be greater than or equal to zero and less than maximum characters.");
        }

        var results =
            new List<TextChunk>();

        if (string.IsNullOrWhiteSpace(
                text))
        {
            return results;
        }

        var start =
            0;

        while (start < text.Length)
        {
            var length =
                Math.Min(
                    maximumCharacters,
                    text.Length - start);

            var end =
                start + length;

            // =================================================
            // Try to split at natural boundary
            // =================================================

            if (end < text.Length)
            {
                var searchLength =
                    end - start;

                var candidate =
                    text.LastIndexOfAny(
                        new[]
                        {
                            '\n',
                            '.',
                            '!',
                            '?',
                            ' '
                        },
                        end - 1,
                        searchLength);

                if (
                    candidate >
                    start +
                    maximumCharacters / 2)
                {
                    end =
                        candidate + 1;
                }
            }

            // =================================================
            // Extract chunk
            // =================================================

            var content =
                text[start..end]
                    .Trim();

            if (!string.IsNullOrWhiteSpace(
                    content))
            {
                results.Add(
                    new TextChunk(
                        content,
                        start,
                        end));
            }

            // =================================================
            // End reached
            // =================================================

            if (end >= text.Length)
            {
                break;
            }

            // =================================================
            // Apply overlap
            // =================================================

            start =
                Math.Max(
                    start + 1,
                    end - overlap);
        }

        return results;
    }

    // =========================================================
    // Estimate tokens
    // =========================================================

    private static int EstimateTokens(
        string value)
    {
        if (string.IsNullOrWhiteSpace(
                value))
        {
            return 0;
        }

        /*
         * Simple approximation.
         *
         * Later you can replace this with the tokenizer
         * used by your actual AI model.
         */
        return Math.Max(
            1,
            value.Split(
                (char[]?)null,
                StringSplitOptions.RemoveEmptyEntries)
                .Length);
    }

    // =========================================================
    // Internal chunk model
    // =========================================================

    private sealed record TextChunk(
        string Content,
        int Start,
        int End);
}