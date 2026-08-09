using AiChatbot.Application.Common.Exceptions;
using AiChatbot.Application.Common.Models;
using AiChatbot.Application.Common.Security;
using AiChatbot.Domain.Modules.Models.Entities;
using AiChatbot.Persistence;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AiChatbot.Api.Controllers.V1;

[ApiVersion(1.0)]
[Authorize(Policy = Permissions.ModelsManage)]
[Route("api/v{version:apiVersion}/models/{modelId:guid}/configurations")]
public sealed class ModelConfigurationsController(ApplicationDbContext db) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ApiResponse<object>>> GetAll(
        Guid modelId,
        CancellationToken cancellationToken)
    {
        await EnsureModelExistsAsync(modelId, cancellationToken);

        var items = await db.ModelConfigurations
            .AsNoTracking()
            .Where(x => x.ModelId == modelId)
            .OrderByDescending(x => x.IsDefault)
            .ThenBy(x => x.Name)
            .Select(x => new
            {
                x.Id,
                x.Name,
                x.Temperature,
                x.TopP,
                x.TopK,
                x.MaximumOutputTokens,
                x.FrequencyPenalty,
                x.PresencePenalty,
                x.StopSequencesJson,
                x.SystemPrompt,
                x.IsDefault,
                x.CreatedAtUtc,
                x.UpdatedAtUtc
            })
            .ToListAsync(cancellationToken);

        return Success<object>(items, "Model configurations retrieved successfully.");
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> GetById(
        Guid modelId,
        Guid id,
        CancellationToken cancellationToken)
    {
        var item = await db.ModelConfigurations
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id && x.ModelId == modelId, cancellationToken)
            ?? throw new NotFoundException("Model configuration was not found.");

        return Success<object>(new
        {
            item.Id,
            item.ModelId,
            item.Name,
            item.Temperature,
            item.TopP,
            item.TopK,
            item.MaximumOutputTokens,
            item.FrequencyPenalty,
            item.PresencePenalty,
            item.StopSequencesJson,
            item.SystemPrompt,
            item.IsDefault,
            item.CreatedAtUtc,
            item.UpdatedAtUtc
        });
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<object>>> Create(
        Guid modelId,
        ConfigurationRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureModelExistsAsync(modelId, cancellationToken);
        Validate(request);

        if (request.IsDefault)
            await ClearCurrentDefaultAsync(modelId, null, cancellationToken);

        var item = ModelConfiguration.Create(
            modelId,
            request.Name,
            request.Temperature,
            request.MaximumOutputTokens,
            request.IsDefault);

        item.Update(
            request.Name,
            request.Temperature,
            request.TopP,
            request.TopK,
            request.MaximumOutputTokens,
            request.FrequencyPenalty,
            request.PresencePenalty,
            request.StopSequencesJson,
            request.SystemPrompt);

        db.ModelConfigurations.Add(item);
        await db.SaveChangesAsync(cancellationToken);

        return CreatedSuccess<object>(new
        {
            item.Id,
            item.ModelId,
            item.Name,
            item.Temperature,
            item.TopP,
            item.TopK,
            item.MaximumOutputTokens,
            item.FrequencyPenalty,
            item.PresencePenalty,
            item.StopSequencesJson,
            item.SystemPrompt,
            item.IsDefault
        }, "Model configuration created successfully.");
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> Update(
        Guid modelId,
        Guid id,
        ConfigurationRequest request,
        CancellationToken cancellationToken)
    {
        Validate(request);

        var item = await db.ModelConfigurations
            .FirstOrDefaultAsync(x => x.Id == id && x.ModelId == modelId, cancellationToken)
            ?? throw new NotFoundException("Model configuration was not found.");

        if (request.IsDefault)
            await ClearCurrentDefaultAsync(modelId, id, cancellationToken);

        item.Update(
            request.Name,
            request.Temperature,
            request.TopP,
            request.TopK,
            request.MaximumOutputTokens,
            request.FrequencyPenalty,
            request.PresencePenalty,
            request.StopSequencesJson,
            request.SystemPrompt);
        item.SetDefault(request.IsDefault);

        await db.SaveChangesAsync(cancellationToken);

        return Success<object>(new
        {
            item.Id,
            item.ModelId,
            item.Name,
            item.Temperature,
            item.TopP,
            item.TopK,
            item.MaximumOutputTokens,
            item.FrequencyPenalty,
            item.PresencePenalty,
            item.StopSequencesJson,
            item.SystemPrompt,
            item.IsDefault
        }, "Model configuration updated successfully.");
    }

    [HttpPatch("{id:guid}/set-default")]
    public async Task<ActionResult<ApiResponse<object>>> SetDefault(
        Guid modelId,
        Guid id,
        CancellationToken cancellationToken)
    {
        var item = await db.ModelConfigurations
            .FirstOrDefaultAsync(x => x.Id == id && x.ModelId == modelId, cancellationToken)
            ?? throw new NotFoundException("Model configuration was not found.");

        await ClearCurrentDefaultAsync(modelId, id, cancellationToken);
        item.SetDefault(true);
        await db.SaveChangesAsync(cancellationToken);

        return Success<object>(new { item.Id, item.IsDefault }, "Default model configuration updated successfully.");
    }

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> Delete(
        Guid modelId,
        Guid id,
        CancellationToken cancellationToken)
    {
        var item = await db.ModelConfigurations
            .FirstOrDefaultAsync(x => x.Id == id && x.ModelId == modelId, cancellationToken)
            ?? throw new NotFoundException("Model configuration was not found.");

        if (item.IsDefault)
            throw new ConflictException("The default model configuration cannot be deleted.");

        item.SoftDelete();
        await db.SaveChangesAsync(cancellationToken);
        return Success<object>(new { }, "Model configuration deleted successfully.");
    }

    private async Task EnsureModelExistsAsync(Guid modelId, CancellationToken cancellationToken)
    {
        if (!await db.AiModels.AnyAsync(x => x.Id == modelId, cancellationToken))
            throw new NotFoundException("Model was not found.");
    }

    private async Task ClearCurrentDefaultAsync(Guid modelId, Guid? exceptId, CancellationToken cancellationToken)
    {
        var current = await db.ModelConfigurations
            .Where(x => x.ModelId == modelId && x.IsDefault && (!exceptId.HasValue || x.Id != exceptId.Value))
            .ToListAsync(cancellationToken);

        foreach (var old in current)
            old.SetDefault(false);
    }

    private static void Validate(ConfigurationRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new ArgumentException("Configuration name is required.");
        if (request.Temperature is < 0 or > 2)
            throw new ArgumentException("Temperature must be between 0 and 2.");
        if (request.TopP is < 0 or > 1)
            throw new ArgumentException("TopP must be between 0 and 1.");
        if (request.TopK is <= 0)
            throw new ArgumentException("TopK must be greater than zero when supplied.");
        if (request.MaximumOutputTokens <= 0)
            throw new ArgumentException("MaximumOutputTokens must be greater than zero.");
    }

    public sealed record ConfigurationRequest(
        string Name,
        decimal Temperature,
        int MaximumOutputTokens,
        decimal TopP = 1m,
        int? TopK = null,
        decimal FrequencyPenalty = 0m,
        decimal PresencePenalty = 0m,
        string? StopSequencesJson = null,
        string? SystemPrompt = null,
        bool IsDefault = false);
}
