using System.Security.Cryptography;

using AiChatbot.Api.Extensions;
using AiChatbot.Api.Services;

using AiChatbot.Application.Abstractions.Knowledge;
using AiChatbot.Application.Common.Exceptions;
using AiChatbot.Application.Common.Models;
using AiChatbot.Application.Contracts.Knowledge;

using AiChatbot.Domain.Modules.Knowledge.Entities;

using AiChatbot.Persistence;

using Asp.Versioning;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AiChatbot.Api.Controllers.V1;

[ApiVersion(1.0)]
[Authorize]
[Route("api/v{version:apiVersion}")]
public sealed class KnowledgeBasesController(
    ApplicationDbContext db,
    IKnowledgeSearchService search,
    IConfiguration configuration,
    FeatureGate features)
    : ApiControllerBase
{
    // =========================================================
    // ALLOWED DOCUMENT TYPES
    // =========================================================

    private static readonly Dictionary<string, string[]> AllowedTypes =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [".txt"] =
            [
                "text/plain"
            ],

            [".md"] =
            [
                "text/markdown",
                "text/plain"
            ],

            [".csv"] =
            [
                "text/csv",
                "application/vnd.ms-excel",
                "text/plain"
            ],

            [".json"] =
            [
                "application/json",
                "text/json",
                "text/plain"
            ],

            [".jsonl"] =
            [
                "application/jsonl",
                "application/x-ndjson",
                "text/plain"
            ],

            [".pdf"] =
            [
                "application/pdf"
            ],

            [".docx"] =
            [
                "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                "application/octet-stream"
            ]
        };

    // =========================================================
    // GET KNOWLEDGE BASES
    // =========================================================

    [HttpGet("knowledge-bases")]
    public async Task<ActionResult<ApiResponse<object>>> GetAll(
        CancellationToken cancellationToken)
    {
        var userId =
            User.GetUserId();

        var entities =
            await db.KnowledgeBases
                .AsNoTracking()
                .Where(x =>
                    x.OwnerUserId == userId)
                .OrderByDescending(x =>
                    x.UpdatedAtUtc ??
                    x.CreatedAtUtc)
                .Select(x => new
                {
                    Entity = x,

                    DocumentCount =
                        x.Documents.Count
                })
                .ToListAsync(
                    cancellationToken);

        var items =
            entities
                .Select(x => new
                {
                    x.Entity.Id,
                    x.Entity.Name,
                    x.Entity.Description,
                    x.Entity.Visibility,

                    Status =
                        x.Entity.Status.ToString(),

                    x.Entity.CreatedAtUtc,
                    x.Entity.UpdatedAtUtc,

                    DocumentCount =
                        x.DocumentCount
                })
                .ToList();

        return Success<object>(
            items,
            "Knowledge bases retrieved successfully.");
    }

    // =========================================================
    // GET KNOWLEDGE BASE BY ID
    // =========================================================

    [HttpGet("knowledge-bases/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        ValidateId(id);

        var userId =
            User.GetUserId();

        var knowledgeBase =
            await OwnedAsync(
                id,
                userId,
                cancellationToken);

        var documentCount =
            await db.KnowledgeDocuments
                .CountAsync(
                    x =>
                        x.KnowledgeBaseId ==
                        id,
                    cancellationToken);

        return Success<object>(
            new
            {
                knowledgeBase.Id,
                knowledgeBase.Name,
                knowledgeBase.Description,
                knowledgeBase.Visibility,

                Status =
                    knowledgeBase.Status.ToString(),

                knowledgeBase.CreatedAtUtc,
                knowledgeBase.UpdatedAtUtc,

                DocumentCount =
                    documentCount
            },
            "Knowledge base retrieved successfully.");
    }

    // =========================================================
    // CREATE KNOWLEDGE BASE
    // =========================================================

    [HttpPost("knowledge-bases")]
    public async Task<ActionResult<ApiResponse<object>>> Create(
        CreateKnowledgeBaseRequest request,
        CancellationToken cancellationToken)
    {
        ValidateKnowledgeBaseName(
            request.Name);

        var userId =
            User.GetUserId();

        var knowledgeBase =
            KnowledgeBase.Create(
                request.Name.Trim(),
                userId,
                NormalizeDescription(
                    request.Description));

        db.KnowledgeBases.Add(
            knowledgeBase);

        await db.SaveChangesAsync(
            cancellationToken);

        return CreatedSuccess<object>(
            new
            {
                knowledgeBase.Id,
                knowledgeBase.Name,
                knowledgeBase.Description,
                knowledgeBase.Visibility,

                Status =
                    knowledgeBase.Status.ToString()
            },
            "Knowledge base created successfully.");
    }

    // =========================================================
    // UPDATE KNOWLEDGE BASE
    // =========================================================

    [HttpPut("knowledge-bases/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> Update(
        Guid id,
        UpdateKnowledgeBaseRequest request,
        CancellationToken cancellationToken)
    {
        ValidateId(id);

        ValidateKnowledgeBaseName(
            request.Name);

        var userId =
            User.GetUserId();

        var knowledgeBase =
            await OwnedAsync(
                id,
                userId,
                cancellationToken);

        knowledgeBase.Update(
            request.Name.Trim(),
            NormalizeDescription(
                request.Description),
            request.Visibility);

        await db.SaveChangesAsync(
            cancellationToken);

        return Success<object>(
            new
            {
                knowledgeBase.Id,
                knowledgeBase.Name,
                knowledgeBase.Description,
                knowledgeBase.Visibility,

                Status =
                    knowledgeBase.Status.ToString()
            },
            "Knowledge base updated successfully.");
    }

    // =========================================================
    // DELETE KNOWLEDGE BASE
    // =========================================================

    [HttpDelete("knowledge-bases/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> Delete(
        Guid id,
        CancellationToken cancellationToken)
    {
        ValidateId(id);

        var userId =
            User.GetUserId();

        var knowledgeBase =
            await OwnedAsync(
                id,
                userId,
                cancellationToken);

        knowledgeBase.SoftDelete(
            userId);

        await db.SaveChangesAsync(
            cancellationToken);

        return Success<object>(
            new
            {
                knowledgeBase.Id
            },
            "Knowledge base deleted successfully.");
    }

    // =========================================================
    // GET DOCUMENTS
    // =========================================================

    [HttpGet("knowledge-bases/{id:guid}/documents")]
    public async Task<ActionResult<ApiResponse<object>>> Documents(
        Guid id,
        CancellationToken cancellationToken)
    {
        ValidateId(id);

        var userId =
            User.GetUserId();

        _ = await OwnedAsync(
            id,
            userId,
            cancellationToken);

        var documents =
            await db.KnowledgeDocuments
                .AsNoTracking()
                .Where(x =>
                    x.KnowledgeBaseId ==
                    id)
                .OrderByDescending(x =>
                    x.CreatedAtUtc)
                .Select(x => new
                {
                    x.Id,
                    x.Title,
                    x.OriginalFileName,
                    x.ContentType,
                    x.FileSize,
                    x.FileHash,

                    ProcessingStatus =
                        x.ProcessingStatus.ToString(),

                    x.ProcessingError,
                    x.TotalChunks,
                    x.CreatedAtUtc,
                    x.ProcessedAtUtc
                })
                .ToListAsync(
                    cancellationToken);

        return Success<object>(
            documents,
            "Documents retrieved successfully.");
    }

    // =========================================================
    // UPLOAD DOCUMENT
    // =========================================================

    [HttpPost("knowledge-bases/{id:guid}/documents")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(30 * 1024 * 1024)]
    public async Task<ActionResult<ApiResponse<object>>> UploadDocument(
        Guid id,
        [FromForm] UploadDocumentRequest request,
        CancellationToken cancellationToken)
    {
        ValidateId(id);

        // -----------------------------------------------------
        // Feature flag
        // -----------------------------------------------------

        await features.EnsureEnabledAsync(
            "AllowFileUploads",
            cancellationToken);

        var userId =
            User.GetUserId();

        // -----------------------------------------------------
        // Validate knowledge-base ownership
        // -----------------------------------------------------

        _ = await OwnedAsync(
            id,
            userId,
            cancellationToken);

        // -----------------------------------------------------
        // Validate file
        // -----------------------------------------------------

        var file =
            request.File;

        if (file is null)
        {
            throw new FileUploadException(
                "Document file is required.");
        }

        var maxMb =
            configuration.GetValue(
                "FileStorage:MaximumAttachmentSizeMb",
                25);

        var maximumBytes =
            maxMb *
            1024L *
            1024L;

        if (file.Length <= 0)
        {
            throw new FileUploadException(
                "Document cannot be empty.");
        }

        if (file.Length >
            maximumBytes)
        {
            throw new FileUploadException(
                $"Document cannot exceed {maxMb} MB.");
        }

        // -----------------------------------------------------
        // Validate title
        // -----------------------------------------------------

        if (!string.IsNullOrWhiteSpace(
                request.Title) &&
            request.Title.Trim().Length > 200)
        {
            throw new FileUploadException(
                "Document title cannot exceed 200 characters.");
        }

        // -----------------------------------------------------
        // Safe filename
        // -----------------------------------------------------

        var originalFileName =
            Path.GetFileName(
                file.FileName);

        if (string.IsNullOrWhiteSpace(
                originalFileName))
        {
            throw new FileUploadException(
                "Document filename is invalid.");
        }

        // -----------------------------------------------------
        // Extension
        // -----------------------------------------------------

        var extension =
            Path.GetExtension(
                    originalFileName)
                .ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(
                extension))
        {
            throw new FileUploadException(
                "Document extension is required.");
        }

        // -----------------------------------------------------
        // Content type + extension
        // -----------------------------------------------------

        if (!AllowedTypes.TryGetValue(
                extension,
                out var allowedContentTypes))
        {
            throw new FileUploadException(
                $"Document type '{extension}' is not allowed.");
        }

        if (!allowedContentTypes.Contains(
                file.ContentType,
                StringComparer.OrdinalIgnoreCase))
        {
            throw new FileUploadException(
                "Document content type does not match an allowed file type.");
        }

        // -----------------------------------------------------
        // Read file
        // -----------------------------------------------------

        await using var memoryStream =
            new MemoryStream();

        await file.CopyToAsync(
            memoryStream,
            cancellationToken);

        var binaryData =
            memoryStream.ToArray();

        // -----------------------------------------------------
        // Validate file signature
        // -----------------------------------------------------

        ValidateMagicBytes(
            extension,
            binaryData);

        // -----------------------------------------------------
        // SHA-256
        // -----------------------------------------------------

        var fileHash =
            Convert
                .ToHexString(
                    SHA256.HashData(
                        binaryData))
                .ToLowerInvariant();

        // -----------------------------------------------------
        // Title
        // -----------------------------------------------------

        var title =
            string.IsNullOrWhiteSpace(
                request.Title)
                ? Path.GetFileNameWithoutExtension(
                    originalFileName)
                : request.Title.Trim();

        // -----------------------------------------------------
        // Create document
        // -----------------------------------------------------

        var document =
            KnowledgeDocument.Create(
                id,
                userId,
                title,
                originalFileName,
                file.ContentType,
                binaryData,
                fileHash);

        db.KnowledgeDocuments.Add(
            document);

        await db.SaveChangesAsync(
            cancellationToken);

        // -----------------------------------------------------
        // Response
        // -----------------------------------------------------

        return CreatedSuccess<object>(
            new
            {
                document.Id,
                document.KnowledgeBaseId,
                document.Title,
                document.OriginalFileName,
                document.ContentType,
                document.FileSize,
                document.FileHash,

                ProcessingStatus =
                    document.ProcessingStatus.ToString(),

                document.CreatedAtUtc
            },
            "Document uploaded and queued for processing.");
    }

    // =========================================================
    // GET DOCUMENT
    // =========================================================

    [HttpGet("documents/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> Document(
        Guid id,
        CancellationToken cancellationToken)
    {
        ValidateId(id);

        var userId =
            User.GetUserId();

        var document =
            await db.KnowledgeDocuments
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x =>
                        x.Id == id &&
                        x.KnowledgeBase.OwnerUserId ==
                        userId,
                    cancellationToken)
            ?? throw new NotFoundException(
                "Document was not found.");

        return Success<object>(
            new
            {
                document.Id,
                document.KnowledgeBaseId,
                document.Title,
                document.OriginalFileName,
                document.ContentType,
                document.FileSize,
                document.FileHash,

                ProcessingStatus =
                    document.ProcessingStatus.ToString(),

                document.ProcessingError,
                document.TotalChunks,
                document.CreatedAtUtc,
                document.ProcessedAtUtc
            },
            "Document retrieved successfully.");
    }

    // =========================================================
    // DOWNLOAD DOCUMENT
    // =========================================================

    [HttpGet("documents/{id:guid}/download")]
    public async Task<IActionResult> Download(
        Guid id,
        CancellationToken cancellationToken)
    {
        ValidateId(id);

        var userId =
            User.GetUserId();

        var document =
            await db.KnowledgeDocuments
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x =>
                        x.Id == id &&
                        x.KnowledgeBase.OwnerUserId ==
                        userId,
                    cancellationToken)
            ?? throw new NotFoundException(
                "Document was not found.");

        return File(
            document.BinaryData,
            document.ContentType,
            document.OriginalFileName);
    }

    // =========================================================
    // DELETE DOCUMENT
    // =========================================================

    [HttpDelete("documents/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteDocument(
        Guid id,
        CancellationToken cancellationToken)
    {
        ValidateId(id);

        var userId =
            User.GetUserId();

        var document =
            await db.KnowledgeDocuments
                .FirstOrDefaultAsync(
                    x =>
                        x.Id == id &&
                        x.KnowledgeBase.OwnerUserId ==
                        userId,
                    cancellationToken)
            ?? throw new NotFoundException(
                "Document was not found.");

        db.KnowledgeDocuments.Remove(
            document);

        await db.SaveChangesAsync(
            cancellationToken);

        return Success<object>(
            new
            {
                document.Id
            },
            "Document deleted successfully.");
    }

    // =========================================================
    // REPROCESS DOCUMENT
    // =========================================================

    [HttpPost("documents/{id:guid}/reprocess")]
    public async Task<ActionResult<ApiResponse<object>>> Reprocess(
        Guid id,
        CancellationToken cancellationToken)
    {
        ValidateId(id);

        var userId =
            User.GetUserId();

        var document =
            await db.KnowledgeDocuments
                .FirstOrDefaultAsync(
                    x =>
                        x.Id == id &&
                        x.KnowledgeBase.OwnerUserId ==
                        userId,
                    cancellationToken)
            ?? throw new NotFoundException(
                "Document was not found.");

        var oldChunks =
            await db.DocumentChunks
                .Where(x =>
                    x.KnowledgeDocumentId ==
                    id)
                .ToListAsync(
                    cancellationToken);

        if (oldChunks.Count > 0)
        {
            db.DocumentChunks.RemoveRange(
                oldChunks);
        }

        document.Requeue();

        await db.SaveChangesAsync(
            cancellationToken);

        return Success<object>(
            new
            {
                document.Id,

                ProcessingStatus =
                    document.ProcessingStatus.ToString()
            },
            "Document queued for reprocessing.");
    }

    // =========================================================
    // SEARCH KNOWLEDGE BASE
    // =========================================================

    [HttpPost("knowledge-bases/{id:guid}/search")]
    public async Task<
        ActionResult<ApiResponse<IReadOnlyList<KnowledgeSearchItem>>>> Search(
        Guid id,
        KnowledgeSearchRequest request,
        CancellationToken cancellationToken)
    {
        ValidateId(id);

        if (string.IsNullOrWhiteSpace(
                request.Query))
        {
            throw new ArgumentException(
                "Search query is required.",
                nameof(request.Query));
        }

        if (request.TopK is < 1 or > 100)
        {
            throw new ArgumentOutOfRangeException(
                nameof(request.TopK),
                "TopK must be between 1 and 100.");
        }

        if (request.MinimumScore is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(request.MinimumScore),
                "MinimumScore must be between 0 and 1.");
        }

        var userId =
            User.GetUserId();

        _ = await OwnedAsync(
            id,
            userId,
            cancellationToken);

        var results =
            await search.SearchAsync(
                id,
                request.Query.Trim(),
                request.TopK,
                request.MinimumScore,
                cancellationToken);

        var items =
            results
                .Select(x =>
                    new KnowledgeSearchItem(
                        x.DocumentId,
                        x.ChunkId,
                        x.DocumentTitle,
                        x.Content,
                        x.Score))
                .ToList();

        return Success<IReadOnlyList<KnowledgeSearchItem>>(
            items,
            "Knowledge search completed successfully.");
    }

    // =========================================================
    // OWNED KNOWLEDGE BASE
    // =========================================================

    private async Task<KnowledgeBase> OwnedAsync(
        Guid id,
        Guid userId,
        CancellationToken cancellationToken)
    {
        return await db.KnowledgeBases
            .FirstOrDefaultAsync(
                x =>
                    x.Id == id &&
                    x.OwnerUserId ==
                    userId,
                cancellationToken)
            ?? throw new NotFoundException(
                "Knowledge base was not found.");
    }

    // =========================================================
    // VALIDATE MAGIC BYTES
    // =========================================================

    private static void ValidateMagicBytes(
        string extension,
        byte[] data)
    {
        if (data.Length == 0)
        {
            throw new FileUploadException(
                "Document is empty.");
        }

        // -----------------------------------------------------
        // PDF
        // %PDF-
        // -----------------------------------------------------

        if (extension.Equals(
                ".pdf",
                StringComparison.OrdinalIgnoreCase))
        {
            if (data.Length < 5 ||
                System.Text.Encoding.ASCII.GetString(
                    data,
                    0,
                    5) != "%PDF-")
            {
                throw new FileUploadException(
                    "PDF signature is invalid.");
            }
        }

        // -----------------------------------------------------
        // DOCX
        // DOCX is ZIP based => PK
        // -----------------------------------------------------

        if (extension.Equals(
                ".docx",
                StringComparison.OrdinalIgnoreCase))
        {
            if (data.Length < 4 ||
                data[0] != 0x50 ||
                data[1] != 0x4B)
            {
                throw new FileUploadException(
                    "DOCX ZIP signature is invalid.");
            }
        }
    }

    // =========================================================
    // VALIDATE KNOWLEDGE-BASE NAME
    // =========================================================

    private static void ValidateKnowledgeBaseName(
        string? name)
    {
        if (string.IsNullOrWhiteSpace(
                name))
        {
            throw new ArgumentException(
                "Knowledge-base name is required.",
                nameof(name));
        }

        if (name.Trim().Length > 200)
        {
            throw new ArgumentException(
                "Knowledge-base name cannot exceed 200 characters.",
                nameof(name));
        }
    }

    // =========================================================
    // NORMALIZE DESCRIPTION
    // =========================================================

    private static string? NormalizeDescription(
        string? description)
    {
        return string.IsNullOrWhiteSpace(
                description)
            ? null
            : description.Trim();
    }

    // =========================================================
    // VALIDATE ID
    // =========================================================

    private static void ValidateId(
        Guid id)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException(
                "Id cannot be empty.",
                nameof(id));
        }
    }

    // =========================================================
    // FORM REQUEST
    // =========================================================

    public sealed class UploadDocumentRequest
    {
        public string? Title { get; init; }

        public IFormFile File { get; init; } = default!;
    }
}