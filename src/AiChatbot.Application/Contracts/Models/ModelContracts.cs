namespace AiChatbot.Application.Contracts.Models;

public sealed record CreateModelRequest(string Name, string Slug, string Provider);

public sealed record UpdateModelRequest(
    string Name,
    string? Description,
    int ContextWindow,
    int MaximumOutputTokens,
    decimal DefaultTemperature,
    bool IsPublic);

public sealed record CreateModelVersionRequest(string VersionName, int VersionNumber);

public sealed record StartArtifactUploadRequest(
    Guid ModelVersionId,
    string FileName,
    string ContentType,
    long TotalSize,
    string FileHash,
    int TotalChunks);

public sealed record ArtifactUploadResponse(Guid ArtifactId, int TotalChunks, string Status);



public sealed record ModelResponse(
    Guid Id,
    string Name,
    string Slug,
    string Provider,
    string Status,
    bool IsActive,
    bool IsDefault,
    int ContextWindow,
    int MaximumOutputTokens,
    string? Description,
    decimal DefaultTemperature,
    bool IsPublic
);

// public sealed record ModelResponse(
//     Guid Id,
//     string Name,
//     string Slug,
//     string Provider,
//     string Status,
//     bool IsActive,
//     bool IsDefault,
//     int ContextWindow,
//     int MaximumOutputTokens);