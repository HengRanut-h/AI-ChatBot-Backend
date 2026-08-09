using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using AiChatbot.Api.Extensions;
using AiChatbot.Api.Services;

using AiChatbot.Application.Common.Exceptions;
using AiChatbot.Application.Common.Models;
using AiChatbot.Application.Common.Security;
using AiChatbot.Application.Contracts.Training;

using AiChatbot.Domain.Modules.Training.Entities;
using AiChatbot.Domain.Modules.Training.Enums;

using AiChatbot.Persistence;

using Asp.Versioning;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AiChatbot.Api.Controllers.V1;

[ApiVersion(1.0)]
[Authorize(Policy = Permissions.TrainingManage)]
[Route("api/v{version:apiVersion}")]
public sealed class TrainingController(
    ApplicationDbContext db,
    FeatureGate features)
    : ApiControllerBase
{
    // =========================================================
    // GET TRAINING DATASETS
    // =========================================================

    [HttpGet("training-datasets")]
    public async Task<ActionResult<ApiResponse<object>>> Datasets(
        [FromQuery] string? search,
        [FromQuery] TrainingDatasetStatus? status,
        [FromQuery] TrainingDatasetFormat? format,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        ValidatePage(
            pageNumber,
            pageSize);

        var query =
            db.TrainingDatasets
                .AsNoTracking()
                .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var keyword =
                search.Trim();

            query =
                query.Where(
                    x => x.Name.Contains(keyword));
        }

        if (status.HasValue)
        {
            query =
                query.Where(
                    x => x.Status == status.Value);
        }

        if (format.HasValue)
        {
            query =
                query.Where(
                    x => x.Format == format.Value);
        }

        query =
            query.OrderByDescending(
                x => x.CreatedAtUtc);

        var total =
            await query.CountAsync(
                cancellationToken);

        var entities =
            await query
                .Skip(
                    (pageNumber - 1) *
                    pageSize)
                .Take(
                    pageSize)
                .ToListAsync(
                    cancellationToken);

        var rows =
            entities
                .Select(
                    x => (object)new
                    {
                        x.Id,
                        x.Name,
                        x.Description,

                        format =
                            x.Format.ToString(),

                        status =
                            x.Status.ToString(),

                        x.FileSize,
                        x.TotalRecords,
                        x.ValidRecords,
                        x.InvalidRecords,
                        x.CreatedAtUtc
                    })
                .ToList();

        return Success<object>(
            PagedResult<object>.Create(
                rows,
                pageNumber,
                pageSize,
                total));
    }

    // =========================================================
    // GET TRAINING DATASET
    // =========================================================

    [HttpGet("training-datasets/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> Dataset(
        Guid id,
        CancellationToken cancellationToken)
    {
        var item =
            await db.TrainingDatasets
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.Id == id,
                    cancellationToken)
            ?? throw new NotFoundException(
                "Training dataset was not found.");

        return Success<object>(
            new
            {
                item.Id,
                item.Name,
                item.Description,

                format =
                    item.Format.ToString(),

                status =
                    item.Status.ToString(),

                item.OriginalFileName,
                item.ContentType,
                item.FileSize,
                item.FileHash,
                item.TotalRecords,
                item.ValidRecords,
                item.InvalidRecords,
                item.UploadedByUserId,
                item.CreatedAtUtc
            });
    }

    // =========================================================
    // UPLOAD TRAINING DATASET
    // =========================================================

    [HttpPost("training-datasets")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(100 * 1024 * 1024)]
    public async Task<ActionResult<ApiResponse<object>>> UploadDataset(
        [FromForm] UploadTrainingDatasetRequest request,
        CancellationToken cancellationToken)
    {
        await features.EnsureEnabledAsync(
            "AllowModelTraining",
            cancellationToken);

        // -----------------------------------------------------
        // Validate name
        // -----------------------------------------------------

        if (string.IsNullOrWhiteSpace(
                request.Name))
        {
            throw new ArgumentException(
                "Dataset name is required.",
                nameof(request.Name));
        }

        // -----------------------------------------------------
        // Validate file
        // -----------------------------------------------------

        var file =
            request.File;

        if (file is null)
        {
            throw new FileUploadException(
                "Dataset file is required.");
        }

        if (file.Length <= 0 ||
            file.Length >
            100 * 1024L * 1024L)
        {
            throw new FileUploadException(
                "Dataset must be between 1 byte and 100 MB.");
        }

        // -----------------------------------------------------
        // Validate extension
        // -----------------------------------------------------

        var originalFileName =
            Path.GetFileName(
                file.FileName);

        var extension =
            Path.GetExtension(
                    originalFileName)
                .ToLowerInvariant();

        var format =
            extension switch
            {
                ".jsonl" =>
                    TrainingDatasetFormat.Jsonl,

                ".json" =>
                    TrainingDatasetFormat.Json,

                ".csv" =>
                    TrainingDatasetFormat.Csv,

                _ =>
                    throw new FileUploadException(
                        "Only .jsonl, .json, and .csv training datasets are supported.")
            };

        // -----------------------------------------------------
        // Read dataset
        // -----------------------------------------------------

        await using var memory =
            new MemoryStream();

        await file.CopyToAsync(
            memory,
            cancellationToken);

        var data =
            memory.ToArray();

        if (data.Length == 0)
        {
            throw new FileUploadException(
                "Dataset file is empty.");
        }

        // -----------------------------------------------------
        // Calculate SHA-256
        // -----------------------------------------------------

        var hash =
            Convert
                .ToHexString(
                    SHA256.HashData(data))
                .ToLowerInvariant();

        // -----------------------------------------------------
        // Create dataset
        // -----------------------------------------------------

        var dataset =
            TrainingDataset.Create(
                request.Name.Trim(),
                format,
                originalFileName,
                string.IsNullOrWhiteSpace(
                    file.ContentType)
                    ? "application/octet-stream"
                    : file.ContentType,
                data,
                hash,
                User.GetUserId());

        dataset.SetDescription(
            string.IsNullOrWhiteSpace(
                request.Description)
                ? null
                : request.Description.Trim());

        db.TrainingDatasets.Add(
            dataset);

        await db.SaveChangesAsync(
            cancellationToken);

        // -----------------------------------------------------
        // Parse dataset
        // -----------------------------------------------------

        var parsed =
            ParseExamples(
                format,
                data);

        var examples =
            parsed
                .Select(
                    x =>
                        TrainingExample.Create(
                            dataset.Id,
                            x.Instruction,
                            x.Input,
                            x.Output,
                            x.MetadataJson,
                            x.Valid
                                ? "Valid"
                                : "Invalid",
                            x.Error))
                .ToList();

        // -----------------------------------------------------
        // Save examples
        // -----------------------------------------------------

        db.TrainingExamples.AddRange(
            examples);

        // -----------------------------------------------------
        // Dataset validation totals
        // -----------------------------------------------------

        var validRecords =
            examples.Count(
                x =>
                    x.ValidationStatus ==
                    "Valid");

        var invalidRecords =
            examples.Count(
                x =>
                    x.ValidationStatus !=
                    "Valid");

        dataset.SetValidation(
            examples.Count,
            validRecords,
            invalidRecords);

        await db.SaveChangesAsync(
            cancellationToken);

        return CreatedSuccess<object>(
            new
            {
                dataset.Id,
                dataset.Name,
                dataset.Description,

                format =
                    dataset.Format.ToString(),

                status =
                    dataset.Status.ToString(),

                dataset.TotalRecords,
                dataset.ValidRecords,
                dataset.InvalidRecords,
                dataset.FileHash
            },
            "Training dataset uploaded and validated successfully.");
    }

    // =========================================================
    // GET DATASET EXAMPLES
    // =========================================================

    [HttpGet("training-datasets/{id:guid}/examples")]
    public async Task<ActionResult<ApiResponse<object>>> Examples(
        Guid id,
        [FromQuery] string? validationStatus,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        ValidatePage(
            pageNumber,
            pageSize);

        var datasetExists =
            await db.TrainingDatasets
                .AnyAsync(
                    x => x.Id == id,
                    cancellationToken);

        if (!datasetExists)
        {
            throw new NotFoundException(
                "Training dataset was not found.");
        }

        var query =
            db.TrainingExamples
                .AsNoTracking()
                .Where(
                    x =>
                        x.TrainingDatasetId ==
                        id);

        if (!string.IsNullOrWhiteSpace(
                validationStatus))
        {
            var status =
                validationStatus.Trim();

            query =
                query.Where(
                    x =>
                        x.ValidationStatus ==
                        status);
        }

        query =
            query.OrderBy(
                x => x.CreatedAtUtc);

        var total =
            await query.CountAsync(
                cancellationToken);

        var entities =
            await query
                .Skip(
                    (pageNumber - 1) *
                    pageSize)
                .Take(
                    pageSize)
                .ToListAsync(
                    cancellationToken);

        var items =
            entities
                .Select(
                    x => (object)new
                    {
                        x.Id,
                        x.Instruction,
                        x.Input,
                        x.ExpectedOutput,
                        x.MetadataJson,
                        x.ValidationStatus,
                        x.ValidationErrors,
                        x.CreatedAtUtc
                    })
                .ToList();

        return Success<object>(
            PagedResult<object>.Create(
                items,
                pageNumber,
                pageSize,
                total));
    }

    // =========================================================
    // DELETE TRAINING DATASET
    // =========================================================

    [HttpDelete("training-datasets/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteDataset(
        Guid id,
        CancellationToken cancellationToken)
    {
        var item =
            await db.TrainingDatasets
                .FirstOrDefaultAsync(
                    x => x.Id == id,
                    cancellationToken)
            ?? throw new NotFoundException(
                "Training dataset was not found.");

        var hasActiveJob =
            await db.TrainingJobs
                .AnyAsync(
                    x =>
                        x.TrainingDatasetId ==
                        id &&
                        x.Status !=
                        TrainingJobStatus.Completed &&
                        x.Status !=
                        TrainingJobStatus.Failed &&
                        x.Status !=
                        TrainingJobStatus.Cancelled,
                    cancellationToken);

        if (hasActiveJob)
        {
            throw new ConflictException(
                "Dataset is used by an active training job.");
        }

        db.TrainingDatasets.Remove(
            item);

        await db.SaveChangesAsync(
            cancellationToken);

        return Success<object>(
            new
            {
                item.Id
            },
            "Training dataset deleted successfully.");
    }

    // =========================================================
    // GET TRAINING JOBS
    // =========================================================

    [HttpGet("training-jobs")]
    public async Task<ActionResult<ApiResponse<object>>> Jobs(
        [FromQuery] TrainingJobStatus? status,
        [FromQuery] Guid? modelId,
        [FromQuery] Guid? datasetId,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        ValidatePage(
            pageNumber,
            pageSize);

        var query =
            db.TrainingJobs
                .AsNoTracking()
                .AsQueryable();

        if (status.HasValue)
        {
            query =
                query.Where(
                    x =>
                        x.Status ==
                        status.Value);
        }

        if (modelId.HasValue)
        {
            query =
                query.Where(
                    x =>
                        x.ModelId ==
                        modelId.Value);
        }

        if (datasetId.HasValue)
        {
            query =
                query.Where(
                    x =>
                        x.TrainingDatasetId ==
                        datasetId.Value);
        }

        query =
            query.OrderByDescending(
                x => x.CreatedAtUtc);

        var total =
            await query.CountAsync(
                cancellationToken);

        var entities =
            await query
                .Skip(
                    (pageNumber - 1) *
                    pageSize)
                .Take(
                    pageSize)
                .ToListAsync(
                    cancellationToken);

        var items =
            entities
                .Select(Map)
                .ToList();

        return Success<object>(
            PagedResult<TrainingJobResponse>.Create(
                items,
                pageNumber,
                pageSize,
                total));
    }

    // =========================================================
    // GET TRAINING JOB
    // =========================================================

    [HttpGet("training-jobs/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> Job(
        Guid id,
        CancellationToken cancellationToken)
    {
        var item =
            await db.TrainingJobs
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.Id == id,
                    cancellationToken)
            ?? throw new NotFoundException(
                "Training job was not found.");

        return Success<object>(
            Map(item));
    }

    // =========================================================
    // CREATE TRAINING JOB
    // =========================================================

    [HttpPost("training-jobs")]
    public async Task<ActionResult<ApiResponse<object>>> CreateJob(
        CreateTrainingJobRequest request,
        CancellationToken cancellationToken)
    {
        await features.EnsureEnabledAsync(
            "AllowModelTraining",
            cancellationToken);

        // -----------------------------------------------------
        // Validate model
        // -----------------------------------------------------

        var modelExists =
            await db.AiModels
                .AnyAsync(
                    x =>
                        x.Id ==
                        request.ModelId &&
                        x.IsActive,
                    cancellationToken);

        if (!modelExists)
        {
            throw new NotFoundException(
                "An active model was not found.");
        }

        // -----------------------------------------------------
        // Validate dataset
        // -----------------------------------------------------

        var dataset =
            await db.TrainingDatasets
                .FirstOrDefaultAsync(
                    x =>
                        x.Id ==
                        request.TrainingDatasetId,
                    cancellationToken)
            ?? throw new NotFoundException(
                "Training dataset was not found.");

        if (dataset.Status !=
            TrainingDatasetStatus.Ready)
        {
            throw new ConflictException(
                "Training dataset must be Ready before a training job can start.");
        }

        // -----------------------------------------------------
        // Validate configuration JSON
        // -----------------------------------------------------

        var configurationJson =
            string.IsNullOrWhiteSpace(
                request.ConfigurationJson)
                ? "{}"
                : request.ConfigurationJson;

        try
        {
            using var _ =
                JsonDocument.Parse(
                    configurationJson);
        }
        catch (JsonException)
        {
            throw new ArgumentException(
                "ConfigurationJson must contain valid JSON.",
                nameof(request.ConfigurationJson));
        }

        // -----------------------------------------------------
        // Create training job
        // -----------------------------------------------------

        var job =
            TrainingJob.Create(
                request.ModelId,
                request.TrainingDatasetId,
                User.GetUserId(),
                configurationJson);

        db.TrainingJobs.Add(
            job);

        await db.SaveChangesAsync(
            cancellationToken);

        return CreatedSuccess<object>(
            Map(job),
            "Training job queued successfully.");
    }

    // =========================================================
    // CANCEL TRAINING JOB
    // =========================================================

    [HttpPost("training-jobs/{id:guid}/cancel")]
    public async Task<ActionResult<ApiResponse<object>>> Cancel(
        Guid id,
        CancellationToken cancellationToken)
    {
        var job =
            await db.TrainingJobs
                .FirstOrDefaultAsync(
                    x => x.Id == id,
                    cancellationToken)
            ?? throw new NotFoundException(
                "Training job was not found.");

        if (job.Status is
            TrainingJobStatus.Completed or
            TrainingJobStatus.Failed or
            TrainingJobStatus.Cancelled)
        {
            throw new ConflictException(
                "Training job is already in a final state.");
        }

        job.Cancel();

        await db.SaveChangesAsync(
            cancellationToken);

        return Success<object>(
            Map(job),
            "Training job cancelled successfully.");
    }

    // =========================================================
    // RETRY TRAINING JOB
    // =========================================================

    [HttpPost("training-jobs/{id:guid}/retry")]
    public async Task<ActionResult<ApiResponse<object>>> Retry(
        Guid id,
        CancellationToken cancellationToken)
    {
        var job =
            await db.TrainingJobs
                .FirstOrDefaultAsync(
                    x => x.Id == id,
                    cancellationToken)
            ?? throw new NotFoundException(
                "Training job was not found.");

        if (job.Status is not
            (TrainingJobStatus.Failed or
             TrainingJobStatus.Cancelled))
        {
            throw new ConflictException(
                "Only failed or cancelled jobs can be retried.");
        }

        job.Retry();

        await db.SaveChangesAsync(
            cancellationToken);

        return Success<object>(
            Map(job),
            "Training job queued again.");
    }

    // =========================================================
    // TRAINING JOB LOGS / METRICS
    // =========================================================

    [HttpGet("training-jobs/{id:guid}/logs")]
    public async Task<ActionResult<ApiResponse<object>>> Logs(
        Guid id,
        CancellationToken cancellationToken)
    {
        var exists =
            await db.TrainingJobs
                .AnyAsync(
                    x => x.Id == id,
                    cancellationToken);

        if (!exists)
        {
            throw new NotFoundException(
                "Training job was not found.");
        }

        var metrics =
            await db.TrainingMetrics
                .AsNoTracking()
                .Where(
                    x =>
                        x.TrainingJobId ==
                        id)
                .OrderBy(
                    x => x.Step)
                .ThenBy(
                    x => x.CreatedAtUtc)
                .Select(
                    x => new
                    {
                        x.Id,
                        x.Step,
                        x.Name,
                        x.Value,
                        x.CreatedAtUtc
                    })
                .ToListAsync(
                    cancellationToken);

        return Success<object>(
            metrics);
    }

    // =========================================================
    // MAP TRAINING JOB
    // =========================================================

    private static TrainingJobResponse Map(
        TrainingJob item)
    {
        return new TrainingJobResponse(
            item.Id,
            item.ModelId,
            item.TrainingDatasetId,
            item.Status.ToString(),
            item.ProgressPercentage,
            item.CurrentStep,
            item.CreatedAtUtc,
            item.FailureReason);
    }

    // =========================================================
    // PAGINATION VALIDATION
    // =========================================================

    private static void ValidatePage(
        int pageNumber,
        int pageSize)
    {
        if (pageNumber < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pageNumber),
                "Page number must be greater than zero.");
        }

        if (pageSize is < 1 or > 100)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pageSize),
                "Page size must be between 1 and 100.");
        }
    }

    // =========================================================
    // PARSE TRAINING DATASET
    // =========================================================

    private static List<ParsedExample> ParseExamples(
        TrainingDatasetFormat format,
        byte[] data)
    {
        var text =
            Encoding.UTF8.GetString(
                data);

        var results =
            new List<ParsedExample>();

        try
        {
            // -------------------------------------------------
            // JSONL
            // -------------------------------------------------

            if (format ==
                TrainingDatasetFormat.Jsonl)
            {
                foreach (var line in
                         text.Split(
                             new[]
                             {
                                 '\r',
                                 '\n'
                             },
                             StringSplitOptions.RemoveEmptyEntries))
                {
                    results.Add(
                        ParseJsonObject(
                            line));
                }
            }

            // -------------------------------------------------
            // JSON
            // -------------------------------------------------

            else if (format ==
                     TrainingDatasetFormat.Json)
            {
                using var document =
                    JsonDocument.Parse(
                        text);

                var root =
                    document.RootElement;

                if (root.ValueKind ==
                    JsonValueKind.Array)
                {
                    foreach (var item in
                             root.EnumerateArray())
                    {
                        results.Add(
                            ParseJsonElement(
                                item));
                    }
                }
                else if (
                    root.ValueKind ==
                    JsonValueKind.Object &&
                    root.TryGetProperty(
                        "items",
                        out var items) &&
                    items.ValueKind ==
                    JsonValueKind.Array)
                {
                    foreach (var item in
                             items.EnumerateArray())
                    {
                        results.Add(
                            ParseJsonElement(
                                item));
                    }
                }
                else
                {
                    results.Add(
                        ParseJsonElement(
                            root));
                }
            }

            // -------------------------------------------------
            // CSV
            // -------------------------------------------------

            else
            {
                results.AddRange(
                    ParseCsv(
                        text));
            }
        }
        catch (Exception ex)
            when (ex is JsonException or FormatException)
        {
            results.Add(
                new ParsedExample(
                    string.Empty,
                    null,
                    string.Empty,
                    null,
                    false,
                    ex.Message));
        }

        return results;
    }

    // =========================================================
    // PARSE JSON OBJECT
    // =========================================================

    private static ParsedExample ParseJsonObject(
        string json)
    {
        using var document =
            JsonDocument.Parse(
                json);

        return ParseJsonElement(
            document.RootElement);
    }

    // =========================================================
    // PARSE JSON ELEMENT
    // =========================================================

    private static ParsedExample ParseJsonElement(
        JsonElement element)
    {
        var instruction =
            GetString(
                element,
                "instruction")
            ??
            GetString(
                element,
                "prompt")
            ??
            string.Empty;

        var input =
            GetString(
                element,
                "input");

        var output =
            GetString(
                element,
                "output")
            ??
            GetString(
                element,
                "expectedOutput")
            ??
            GetString(
                element,
                "response")
            ??
            string.Empty;

        string? metadataJson =
            null;

        if (element.TryGetProperty(
                "metadata",
                out var metadata))
        {
            metadataJson =
                metadata.GetRawText();
        }

        var valid =
            !string.IsNullOrWhiteSpace(
                instruction) &&
            !string.IsNullOrWhiteSpace(
                output);

        return new ParsedExample(
            instruction,
            input,
            output,
            metadataJson,
            valid,
            valid
                ? null
                : "instruction/prompt and output/response are required.");
    }

    // =========================================================
    // GET JSON STRING PROPERTY
    // =========================================================

    private static string? GetString(
        JsonElement element,
        string name)
    {
        return
            element.TryGetProperty(
                name,
                out var property) &&
            property.ValueKind ==
            JsonValueKind.String
                ? property.GetString()
                : null;
    }

    // =========================================================
    // PARSE CSV
    // =========================================================

    private static IEnumerable<ParsedExample> ParseCsv(
        string text)
    {
        var lines =
            text.Split(
                new[]
                {
                    '\r',
                    '\n'
                },
                StringSplitOptions.RemoveEmptyEntries);

        if (lines.Length < 2)
        {
            yield break;
        }

        var headers =
            ParseCsvLine(
                    lines[0])
                .Select(
                    x =>
                        x.Trim()
                            .ToLowerInvariant())
                .ToList();

        for (var i = 1;
             i < lines.Length;
             i++)
        {
            var values =
                ParseCsvLine(
                    lines[i]);

            string Read(
                params string[] names)
            {
                foreach (var name in names)
                {
                    var index =
                        headers.IndexOf(
                            name);

                    if (index >= 0 &&
                        index < values.Count)
                    {
                        return values[index];
                    }
                }

                return string.Empty;
            }

            var instruction =
                Read(
                    "instruction",
                    "prompt");

            var input =
                Read(
                    "input");

            var output =
                Read(
                    "output",
                    "expectedoutput",
                    "response");

            var valid =
                !string.IsNullOrWhiteSpace(
                    instruction) &&
                !string.IsNullOrWhiteSpace(
                    output);

            yield return new ParsedExample(
                instruction,
                string.IsNullOrWhiteSpace(input)
                    ? null
                    : input,
                output,
                null,
                valid,
                valid
                    ? null
                    : "instruction/prompt and output/response are required.");
        }
    }

    // =========================================================
    // PARSE ONE CSV LINE
    // =========================================================

    private static List<string> ParseCsvLine(
        string line)
    {
        var values =
            new List<string>();

        var builder =
            new StringBuilder();

        var quoted =
            false;

        for (var i = 0;
             i < line.Length;
             i++)
        {
            var character =
                line[i];

            if (character == '"')
            {
                if (quoted &&
                    i + 1 < line.Length &&
                    line[i + 1] == '"')
                {
                    builder.Append(
                        '"');

                    i++;
                }
                else
                {
                    quoted =
                        !quoted;
                }
            }
            else if (
                character == ',' &&
                !quoted)
            {
                values.Add(
                    builder.ToString());

                builder.Clear();
            }
            else
            {
                builder.Append(
                    character);
            }
        }

        values.Add(
            builder.ToString());

        return values;
    }

    // =========================================================
    // UPLOAD DATASET FORM REQUEST
    // =========================================================

    public sealed class UploadTrainingDatasetRequest
    {
        public string Name { get; init; } =
            string.Empty;

        public string? Description { get; init; }

        public IFormFile File { get; init; } =
            default!;
    }

    // =========================================================
    // INTERNAL PARSED DATASET RECORD
    // =========================================================

    private sealed record ParsedExample(
        string Instruction,
        string? Input,
        string Output,
        string? MetadataJson,
        bool Valid,
        string? Error);
}