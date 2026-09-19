using System.Security.Cryptography;

using AiChatbot.Api.Extensions;
using AiChatbot.Api.Services;

using AiChatbot.Application.Common.Exceptions;
using AiChatbot.Application.Common.Models;
using AiChatbot.Application.Common.Security;
using AiChatbot.Application.Contracts.Models;

using AiChatbot.Domain.Modules.Models.Entities;
using AiChatbot.Domain.Modules.Models.Enums;

using AiChatbot.Persistence;

using Asp.Versioning;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AiChatbot.Api.Controllers.V1;

[ApiVersion(1.0)]
[Authorize]
[Route("api/v{version:apiVersion}")]
public sealed class ModelsController(
    ApplicationDbContext db,
    IConfiguration configuration,
    FeatureGate features)
    : ApiControllerBase
{
    // =========================================================
    // GET MODELS
    // =========================================================

    [HttpGet("models")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ModelResponse>>>> GetModels(
        [FromQuery] string? search,
        [FromQuery] bool activeOnly = true,
        CancellationToken cancellationToken = default)
    {
        var query =
            db.AiModels
                .AsNoTracking()
                .AsQueryable();

        if (activeOnly)
        {
            query =
                query.Where(
                    x => x.IsActive);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var keyword =
                search.Trim();

            query =
                query.Where(
                    x =>
                        x.Name.Contains(keyword) ||
                        x.Slug.Contains(keyword));
        }

        var entities =
            await query
                .OrderByDescending(
                    x => x.IsDefault)
                .ThenBy(
                    x => x.Name)
                .ToListAsync(
                    cancellationToken);

        var items =
            entities
                .Select(Map)
                .ToList();

        return Success<IReadOnlyList<ModelResponse>>(
            items);
    }

    // =========================================================
    // GET MODEL BY ID
    // =========================================================

    [HttpGet("models/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> GetModel(
        Guid id,
        CancellationToken cancellationToken)
    {
        var model =
            await db.AiModels
                .AsNoTracking()
                .Include(
                    x => x.Configurations)
                .Include(
                    x => x.Versions)
                .FirstOrDefaultAsync(
                    x => x.Id == id,
                    cancellationToken)
            ?? throw new NotFoundException(
                "Model was not found.");

        return Success<object>(
            new
            {
                model = Map(model),

                configurations =
                    model.Configurations
                        .Select(
                            x => new
                            {
                                x.Id,
                                x.Name,
                                x.Temperature,
                                x.TopP,
                                x.TopK,
                                x.MaximumOutputTokens,
                                x.IsDefault
                            }),

                versions =
                    model.Versions
                        .OrderByDescending(
                            x => x.VersionNumber)
                        .Select(
                            x => new
                            {
                                x.Id,
                                x.VersionName,
                                x.VersionNumber,

                                Status =
                                    x.Status.ToString(),

                                x.FileSize,
                                x.FileHash,
                                x.CreatedAtUtc
                            })
            });
    }

    // =========================================================
    // CREATE MODEL
    // =========================================================

    [HttpPost("models")]
    [Authorize(Policy = Permissions.ModelsManage)]
    public async Task<ActionResult<ApiResponse<ModelResponse>>> CreateModel(
        CreateModelRequest request,
        CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<AiModelProvider>(
                request.Provider,
                true,
                out var provider))
        {
            throw new ArgumentException(
                "Provider is invalid.",
                nameof(request.Provider));
        }

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new ArgumentException(
                "Model name is required.",
                nameof(request.Name));
        }

        if (string.IsNullOrWhiteSpace(request.Slug))
        {
            throw new ArgumentException(
                "Model slug is required.",
                nameof(request.Slug));
        }

        var slug =
            request.Slug
                .Trim()
                .ToLowerInvariant();

        var exists =
            await db.AiModels
                .AnyAsync(
                    x => x.Slug == slug,
                    cancellationToken);

        if (exists)
        {
            throw new ConflictException(
                "Model slug already exists.");
        }

        var model =
            AiModel.Create(
                request.Name.Trim(),
                slug,
                provider,
                User.GetUserId());

        db.AiModels.Add(
            model);

        await db.SaveChangesAsync(
            cancellationToken);

        return CreatedSuccess(
            Map(model),
            "Model created successfully.");
    }

    // =========================================================
    // UPDATE MODEL
    // =========================================================

    [HttpPut("models/{id:guid}")]
    [Authorize(Policy = Permissions.ModelsManage)]
    public async Task<ActionResult<ApiResponse<ModelResponse>>> UpdateModel(
        Guid id,
        UpdateModelRequest request,
        CancellationToken cancellationToken)
    {
        var model =
            await FindModel(
                id,
                cancellationToken);

        model.Update(
            request.Name,
            request.Description,
            request.ContextWindow,
            request.MaximumOutputTokens,
            request.DefaultTemperature,
            request.IsPublic);

        await db.SaveChangesAsync(
            cancellationToken);

        return Success(
            Map(model),
            "Model updated successfully.");
    }

    // =========================================================
    // DELETE MODEL
    // =========================================================

    [HttpDelete("models/{id:guid}")]
    [Authorize(Policy = Permissions.ModelsManage)]
    public async Task<ActionResult<ApiResponse<object>>> DeleteModel(
        Guid id,
        CancellationToken cancellationToken)
    {
        var model =
            await FindModel(
                id,
                cancellationToken);

        model.SoftDelete(
            User.GetUserId());

        await db.SaveChangesAsync(
            cancellationToken);

        return Success<object>(
            new
            {
                model.Id
            },
            "Model deleted successfully.");
    }

    // =========================================================
    // ACTIVATE MODEL
    // =========================================================

    [HttpPatch("models/{id:guid}/activate")]
    [Authorize(Policy = Permissions.ModelsManage)]
    public async Task<ActionResult<ApiResponse<ModelResponse>>> Activate(
        Guid id,
        CancellationToken cancellationToken)
    {
        var model =
            await FindModel(
                id,
                cancellationToken);

        model.Activate();

        await db.SaveChangesAsync(
            cancellationToken);

        return Success(
            Map(model),
            "Model activated successfully.");
    }

    // =========================================================
    // DEACTIVATE MODEL
    // =========================================================

    [HttpPatch("models/{id:guid}/deactivate")]
    [Authorize(Policy = Permissions.ModelsManage)]
    public async Task<ActionResult<ApiResponse<ModelResponse>>> Deactivate(
        Guid id,
        CancellationToken cancellationToken)
    {
        var model =
            await FindModel(
                id,
                cancellationToken);

        model.Deactivate();

        await db.SaveChangesAsync(
            cancellationToken);

        return Success(
            Map(model),
            "Model deactivated successfully.");
    }

    // =========================================================
    // SET DEFAULT MODEL
    // =========================================================

    [HttpPatch("models/{id:guid}/set-default")]
    [Authorize(Policy = Permissions.ModelsManage)]
    public async Task<ActionResult<ApiResponse<ModelResponse>>> SetDefault(
        Guid id,
        CancellationToken cancellationToken)
    {
        var model =
            await FindModel(
                id,
                cancellationToken);

        var currentDefaults =
            await db.AiModels
                .Where(
                    x =>
                        x.IsDefault &&
                        x.Id != id)
                .ToListAsync(
                    cancellationToken);

        foreach (var currentDefault
                 in currentDefaults)
        {
            currentDefault.SetDefault(
                false);
        }

        model.SetDefault(
            true);

        await db.SaveChangesAsync(
            cancellationToken);

        return Success(
            Map(model),
            "Default model updated.");
    }

    // =========================================================
    // GET MODEL VERSIONS
    // =========================================================

    [HttpGet("models/{id:guid}/versions")]
    public async Task<ActionResult<ApiResponse<object>>> Versions(
        Guid id,
        CancellationToken cancellationToken)
    {
        var modelExists =
            await db.AiModels
                .AnyAsync(
                    x => x.Id == id,
                    cancellationToken);

        if (!modelExists)
        {
            throw new NotFoundException(
                "Model was not found.");
        }

        var items =
            await db.ModelVersions
                .AsNoTracking()
                .Where(
                    x => x.ModelId == id)
                .OrderByDescending(
                    x => x.VersionNumber)
                .Select(
                    x => new
                    {
                        x.Id,
                        x.VersionName,
                        x.VersionNumber,

                        Status =
                            x.Status.ToString(),

                        x.FileSize,
                        x.FileHash,
                        x.Format,
                        x.CreatedAtUtc
                    })
                .ToListAsync(
                    cancellationToken);

        return Success<object>(
            items);
    }

    // =========================================================
    // CREATE MODEL VERSION
    // =========================================================

    [HttpPost("models/{id:guid}/versions")]
    [Authorize(Policy = Permissions.ModelsManage)]
    public async Task<ActionResult<ApiResponse<object>>> CreateVersion(
        Guid id,
        CreateModelVersionRequest request,
        CancellationToken cancellationToken)
    {
        _ = await FindModel(
            id,
            cancellationToken);

        var versionExists =
            await db.ModelVersions
                .AnyAsync(
                    x =>
                        x.ModelId == id &&
                        x.VersionNumber ==
                        request.VersionNumber,
                    cancellationToken);

        if (versionExists)
        {
            throw new ConflictException(
                "Version number already exists.");
        }

        var version =
            ModelVersion.Create(
                id,
                request.VersionName,
                request.VersionNumber,
                User.GetUserId());

        db.ModelVersions.Add(
            version);

        await db.SaveChangesAsync(
            cancellationToken);

        return CreatedSuccess<object>(
            new
            {
                version.Id,
                version.VersionName,
                version.VersionNumber,

                status =
                    version.Status.ToString()
            });
    }

    // =========================================================
    // START MODEL ARTIFACT UPLOAD
    // =========================================================

    [HttpPost("model-artifacts/start-upload")]
    [Authorize(Policy = Permissions.ModelsManage)]
    public async Task<ActionResult<ApiResponse<ArtifactUploadResponse>>> StartUpload(
        StartArtifactUploadRequest request,
        CancellationToken cancellationToken)
    {
        await features.EnsureEnabledAsync(
            "AllowModelUploads",
            cancellationToken);

        var version =
            await db.ModelVersions
                .FirstOrDefaultAsync(
                    x =>
                        x.Id ==
                        request.ModelVersionId,
                    cancellationToken)
            ?? throw new NotFoundException(
                "Model version was not found.");

        // -----------------------------------------------------
        // Validate total model size
        // -----------------------------------------------------

        var maximumMb =
            configuration.GetValue(
                "FileStorage:MaximumModelFileSizeMb",
                10000);

        var maximumBytes =
            maximumMb *
            1024L *
            1024L;

        if (request.TotalSize <= 0 ||
            request.TotalSize > maximumBytes)
        {
            throw new FileUploadException(
                $"Model artifact exceeds the configured {maximumMb} MB limit.");
        }

        // -----------------------------------------------------
        // Validate total chunks
        // -----------------------------------------------------

        if (request.TotalChunks <= 0 ||
            request.TotalChunks > 100000)
        {
            throw new FileUploadException(
                "TotalChunks is invalid.");
        }

        // -----------------------------------------------------
        // Validate file name
        // -----------------------------------------------------

        if (string.IsNullOrWhiteSpace(
                request.FileName))
        {
            throw new FileUploadException(
                "Artifact file name is required.");
        }

        // -----------------------------------------------------
        // Validate file hash
        // -----------------------------------------------------

        if (string.IsNullOrWhiteSpace(
                request.FileHash))
        {
            throw new FileUploadException(
                "Artifact SHA-256 hash is required.");
        }

        var safeFileName =
            Path.GetFileName(
                request.FileName);

        // -----------------------------------------------------
        // Create artifact
        // -----------------------------------------------------

        var artifact =
            ModelArtifact.Create(
                version.Id,
                safeFileName,
                request.ContentType,
                request.TotalSize,
                request.FileHash,
                request.TotalChunks);

        db.ModelArtifacts.Add(
            artifact);

        await db.SaveChangesAsync(
            cancellationToken);

        var response =
            new ArtifactUploadResponse(
                artifact.Id,
                artifact.TotalChunks,
                artifact.UploadStatus.ToString());

        return CreatedSuccess(
            response,
            "Artifact upload started.");
    }

    // =========================================================
    // UPLOAD MODEL ARTIFACT CHUNK
    // =========================================================

    [HttpPost("model-artifacts/{artifactId:guid}/chunks")]
    [Authorize(Policy = Permissions.ModelsManage)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(15 * 1024 * 1024)]
    public async Task<ActionResult<ApiResponse<object>>> UploadChunk(
        Guid artifactId,
        [FromForm] UploadArtifactChunkRequest request,
        CancellationToken cancellationToken)
    {
        // -----------------------------------------------------
        // Find artifact
        // -----------------------------------------------------

        var artifact =
            await db.ModelArtifacts
                .FirstOrDefaultAsync(
                    x =>
                        x.Id == artifactId,
                    cancellationToken)
            ?? throw new NotFoundException(
                "Artifact was not found.");

        // -----------------------------------------------------
        // Validate chunk index
        // -----------------------------------------------------

        if (request.ChunkIndex < 0 ||
            request.ChunkIndex >=
            artifact.TotalChunks)
        {
            throw new FileUploadException(
                "Chunk index is outside the valid range.");
        }

        // -----------------------------------------------------
        // Prevent duplicate chunk
        // -----------------------------------------------------

        var chunkAlreadyExists =
            await db.ModelArtifactChunks
                .AnyAsync(
                    x =>
                        x.ModelArtifactId ==
                        artifactId &&
                        x.ChunkIndex ==
                        request.ChunkIndex,
                    cancellationToken);

        if (chunkAlreadyExists)
        {
            throw new ConflictException(
                "This chunk index was already uploaded.");
        }

        // -----------------------------------------------------
        // Validate chunk hash
        // -----------------------------------------------------

        if (string.IsNullOrWhiteSpace(
                request.ChunkHash))
        {
            throw new FileUploadException(
                "Chunk SHA-256 hash is required.");
        }

        // -----------------------------------------------------
        // Validate file
        // -----------------------------------------------------

        var file =
            request.File;

        if (file is null)
        {
            throw new FileUploadException(
                "Chunk file is required.");
        }

        var chunkSizeMb =
            configuration.GetValue(
                "FileStorage:ModelChunkSizeMb",
                10);

        var maximumChunkBytes =
            (chunkSizeMb + 1) *
            1024L *
            1024L;

        if (file.Length <= 0)
        {
            throw new FileUploadException(
                "Chunk file cannot be empty.");
        }

        if (file.Length >
            maximumChunkBytes)
        {
            throw new FileUploadException(
                "Chunk exceeds the configured chunk size.");
        }

        // -----------------------------------------------------
        // Read binary data
        // -----------------------------------------------------

        await using var memoryStream =
            new MemoryStream();

        await file.CopyToAsync(
            memoryStream,
            cancellationToken);

        var data =
            memoryStream.ToArray();

        // -----------------------------------------------------
        // Calculate SHA-256
        // -----------------------------------------------------

        var calculatedHash =
            Convert
                .ToHexString(
                    SHA256.HashData(data))
                .ToLowerInvariant();

        // -----------------------------------------------------
        // Verify SHA-256
        // -----------------------------------------------------

        if (!calculatedHash.Equals(
                request.ChunkHash.Trim(),
                StringComparison.OrdinalIgnoreCase))
        {
            throw new FileUploadException(
                "Chunk SHA-256 hash does not match.");
        }

        // -----------------------------------------------------
        // Save model artifact chunk
        // -----------------------------------------------------

        var chunk =
            ModelArtifactChunk.Create(
                artifactId,
                request.ChunkIndex,
                data,
                calculatedHash);

        db.ModelArtifactChunks.Add(
            chunk);

        await db.SaveChangesAsync(
            cancellationToken);

        return CreatedSuccess<object>(
            new
            {
                artifactId,

                chunkIndex =
                    request.ChunkIndex,

                size =
                    data.Length,

                hash =
                    calculatedHash
            },
            "Artifact chunk uploaded successfully.");
    }

    // =========================================================
    // COMPLETE MODEL ARTIFACT UPLOAD
    // =========================================================

    [HttpPost("model-artifacts/{artifactId:guid}/complete")]
    [Authorize(Policy = Permissions.ModelsManage)]
    public async Task<ActionResult<ApiResponse<object>>> CompleteUpload(
        Guid artifactId,
        CancellationToken cancellationToken)
    {
        var artifact =
            await db.ModelArtifacts
                .Include(
                    x => x.ModelVersion)
                .FirstOrDefaultAsync(
                    x =>
                        x.Id == artifactId,
                    cancellationToken)
            ?? throw new NotFoundException(
                "Artifact was not found.");

        // -----------------------------------------------------
        // Verify total uploaded chunks
        // -----------------------------------------------------

        var uploadedChunkCount =
            await db.ModelArtifactChunks
                .CountAsync(
                    x =>
                        x.ModelArtifactId ==
                        artifactId,
                    cancellationToken);

        if (uploadedChunkCount !=
            artifact.TotalChunks)
        {
            throw new ConflictException(
                $"Expected {artifact.TotalChunks} chunks but received {uploadedChunkCount}.");
        }

        // -----------------------------------------------------
        // Start verification
        // -----------------------------------------------------

        artifact.BeginVerification();

        await db.SaveChangesAsync(
            cancellationToken);

        // -----------------------------------------------------
        // Calculate final model hash
        // -----------------------------------------------------

        using var incrementalHash =
            IncrementalHash.CreateHash(
                HashAlgorithmName.SHA256);

        long totalSize = 0;

        // -----------------------------------------------------
        // Verify chunks in correct order
        // -----------------------------------------------------

        for (var index = 0;
             index < artifact.TotalChunks;
             index++)
        {
            var chunk =
                await db.ModelArtifactChunks
                    .AsNoTracking()
                    .SingleAsync(
                        x =>
                            x.ModelArtifactId ==
                            artifactId &&
                            x.ChunkIndex ==
                            index,
                        cancellationToken);

            var calculatedChunkHash =
                Convert
                    .ToHexString(
                        SHA256.HashData(
                            chunk.BinaryData))
                    .ToLowerInvariant();

            // -------------------------------------------------
            // Check stored chunk hash
            // -------------------------------------------------

            if (!calculatedChunkHash.Equals(
                    chunk.ChunkHash,
                    StringComparison.OrdinalIgnoreCase))
            {
                artifact.Fail();

                await db.SaveChangesAsync(
                    cancellationToken);

                throw new FileUploadException(
                    $"Chunk {index} failed hash verification.");
            }

            incrementalHash.AppendData(
                chunk.BinaryData);

            totalSize +=
                chunk.BinaryData.LongLength;
        }

        // -----------------------------------------------------
        // Whole file SHA-256
        // -----------------------------------------------------

        var finalFileHash =
            Convert
                .ToHexString(
                    incrementalHash
                        .GetHashAndReset())
                .ToLowerInvariant();

        // -----------------------------------------------------
        // Verify size + hash
        // -----------------------------------------------------

        if (totalSize !=
                artifact.TotalSize ||
            !finalFileHash.Equals(
                artifact.FileHash,
                StringComparison.OrdinalIgnoreCase))
        {
            artifact.Fail();

            await db.SaveChangesAsync(
                cancellationToken);

            throw new FileUploadException(
                "Complete artifact size or SHA-256 hash does not match.");
        }

        // -----------------------------------------------------
        // Mark artifact completed
        // -----------------------------------------------------

        artifact.Complete();

        // -----------------------------------------------------
        // Mark model version ready
        // -----------------------------------------------------

        artifact.ModelVersion.MarkReady(
            totalSize,
            finalFileHash,
            artifact.FileExtension
                .TrimStart('.'));

        await db.SaveChangesAsync(
            cancellationToken);

        return Success<object>(
            new
            {
                artifact.Id,

                status =
                    artifact.UploadStatus.ToString(),

                totalSize,

                fileHash =
                    finalFileHash
            },
            "Artifact verified successfully.");
    }

    // =========================================================
    // GET ARTIFACT STATUS
    //
    // IMPORTANT:
    // Renamed from ArtifactStatus(...)
    // to GetArtifactStatus(...)
    //
    // This prevents conflict with enum ArtifactStatus.
    // =========================================================

    [HttpGet("model-artifacts/{artifactId:guid}/status")]
    public async Task<ActionResult<ApiResponse<object>>> GetArtifactStatus(
        Guid artifactId,
        CancellationToken cancellationToken)
    {
        var artifact =
            await db.ModelArtifacts
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x =>
                        x.Id == artifactId,
                    cancellationToken)
            ?? throw new NotFoundException(
                "Artifact was not found.");

        var uploadedChunks =
            await db.ModelArtifactChunks
                .CountAsync(
                    x =>
                        x.ModelArtifactId ==
                        artifactId,
                    cancellationToken);

        return Success<object>(
            new
            {
                artifact.Id,
                artifact.FileName,

                status =
                    artifact.UploadStatus.ToString(),

                uploadedChunks,
                artifact.TotalChunks,
                artifact.TotalSize,
                artifact.FileHash
            });
    }

    // =========================================================
    // DOWNLOAD MODEL ARTIFACT
    // =========================================================

    [HttpGet("model-artifacts/{artifactId:guid}/download")]
    [Authorize(Policy = Permissions.ModelsManage)]
    public async Task DownloadArtifact(
        Guid artifactId,
        CancellationToken cancellationToken)
    {
        var artifact =
            await db.ModelArtifacts
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x =>
                        x.Id == artifactId,
                    cancellationToken)
            ?? throw new NotFoundException(
                "Artifact was not found.");

        // -----------------------------------------------------
        // IMPORTANT:
        // Use fully qualified enum name.
        // This completely avoids naming conflicts.
        // -----------------------------------------------------

        if (artifact.UploadStatus !=
            AiChatbot.Domain.Modules.Models.Enums.ArtifactStatus.Completed)
        {
            throw new ConflictException(
                "Artifact upload is not complete.");
        }

        var safeFileName =
            artifact.FileName.Replace(
                "\"",
                string.Empty,
                StringComparison.Ordinal);

        // -----------------------------------------------------
        // Response headers
        // -----------------------------------------------------

        Response.StatusCode =
            StatusCodes.Status200OK;

        Response.ContentType =
            artifact.ContentType;

        Response.ContentLength =
            artifact.TotalSize;

        Response.Headers.ContentDisposition =
            $"attachment; filename=\"{safeFileName}\"";

        // -----------------------------------------------------
        // Stream chunks in correct order
        // -----------------------------------------------------

        for (var index = 0;
             index < artifact.TotalChunks;
             index++)
        {
            var data =
                await db.ModelArtifactChunks
                    .AsNoTracking()
                    .Where(
                        x =>
                            x.ModelArtifactId ==
                            artifactId &&
                            x.ChunkIndex ==
                            index)
                    .Select(
                        x =>
                            x.BinaryData)
                    .SingleAsync(
                        cancellationToken);

            await Response.Body.WriteAsync(
                data,
                cancellationToken);
        }
    }

    // =========================================================
    // DELETE MODEL ARTIFACT
    // =========================================================

    [HttpDelete("model-artifacts/{artifactId:guid}")]
    [Authorize(Policy = Permissions.ModelsManage)]
    public async Task<ActionResult<ApiResponse<object>>> DeleteArtifact(
        Guid artifactId,
        CancellationToken cancellationToken)
    {
        var artifact =
            await db.ModelArtifacts
                .FirstOrDefaultAsync(
                    x =>
                        x.Id == artifactId,
                    cancellationToken)
            ?? throw new NotFoundException(
                "Artifact was not found.");

        db.ModelArtifacts.Remove(
            artifact);

        await db.SaveChangesAsync(
            cancellationToken);

        return Success<object>(
            new
            {
                artifact.Id
            },
            "Artifact deleted.");
    }

    // =========================================================
    // FIND MODEL
    // =========================================================

    private async Task<AiModel> FindModel(
        Guid id,
        CancellationToken cancellationToken)
    {
        return await db.AiModels
            .FirstOrDefaultAsync(
                x =>
                    x.Id == id,
                cancellationToken)
            ?? throw new NotFoundException(
                "Model was not found.");
    }

    // =========================================================
    // MAP MODEL
    // =========================================================
    private static ModelResponse Map(
        AiModel x
    ) =>
        new(
            x.Id,
            x.Name,
            x.Slug,
            x.Provider.ToString(),
            x.Status.ToString(),
            x.IsActive,
            x.IsDefault,
            x.ContextWindow,
            x.MaximumOutputTokens,
            x.Description,
            x.DefaultTemperature,
            x.IsPublic
        );
    // private static ModelResponse Map(
    //     AiModel model)
    // {
    //     return new ModelResponse(
    //         model.Id,
    //         model.Name,
    //         model.Slug,
    //         model.Provider.ToString(),
    //         model.Status.ToString(),
    //         model.IsActive,
    //         model.IsDefault,
    //         model.ContextWindow,
    //         model.MaximumOutputTokens);
    // }

    // =========================================================
    // UPLOAD ARTIFACT CHUNK REQUEST
    // =========================================================

    public sealed class UploadArtifactChunkRequest
    {
        public int ChunkIndex { get; init; }

        public string ChunkHash { get; init; } =
            string.Empty;

        public IFormFile File { get; init; } =
            default!;
    }
}