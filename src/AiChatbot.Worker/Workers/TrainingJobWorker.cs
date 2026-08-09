using System.Security.Cryptography;
using AiChatbot.Application.Abstractions.Training;
using AiChatbot.Domain.Modules.Administration.Entities;
using AiChatbot.Domain.Modules.Models.Entities;
using AiChatbot.Domain.Modules.Training.Enums;
using AiChatbot.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AiChatbot.Worker.Workers;

public sealed class TrainingJobWorker(IServiceScopeFactory scopeFactory, IConfiguration configuration, ILogger<TrainingJobWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await ProcessOneAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
            catch (Exception ex) { logger.LogError(ex, "Training worker iteration failed."); }
            await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
        }
    }

    private async Task ProcessOneAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var runtime = scope.ServiceProvider.GetRequiredService<ITrainingRuntime>();
        var job = await db.TrainingJobs.Include(x => x.TrainingDataset).FirstOrDefaultAsync(x => x.Status == TrainingJobStatus.Pending, ct);
        if (job is null) return;

        job.Start();
        await db.SaveChangesAsync(ct);
        string? outputPath = null;
        try
        {
            var result = await runtime.RunAsync(new TrainingRuntimeRequest(job.Id, job.ModelId, job.TrainingDataset.OriginalFileName, job.TrainingDataset.BinaryData, job.ConfigurationJson), ct);
            outputPath = result.OutputModelPath;
            if (!result.Succeeded) { job.Fail(result.Error ?? "Training runtime failed."); await db.SaveChangesAsync(ct); return; }
            if (job.Status == TrainingJobStatus.Cancelled) return;

            var nextVersion = (await db.ModelVersions.Where(x => x.ModelId == job.ModelId).MaxAsync(x => (int?)x.VersionNumber, ct) ?? 0) + 1;
            var version = ModelVersion.Create(job.ModelId, $"training-{nextVersion}", nextVersion, job.RequestedByUserId);
            db.ModelVersions.Add(version);
            await db.SaveChangesAsync(ct);

            if (!string.IsNullOrWhiteSpace(outputPath) && File.Exists(outputPath))
            {
                await PersistArtifactAsync(db, version, outputPath, ct);
            }
            else
            {
                version.MarkExternalReady();
            }

            job.Complete(version.Id, result.MetricsJson);
            db.Notifications.Add(Notification.Create(job.RequestedByUserId, "Training completed", $"Training job {job.Id} completed and created model version {version.VersionName}.", "Training", $"/training/jobs/{job.Id}"));
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Training job {JobId} completed.", job.Id);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            job.Fail(ex.Message.Length > 4000 ? ex.Message[..4000] : ex.Message);
            await db.SaveChangesAsync(CancellationToken.None);
            logger.LogError(ex, "Training job {JobId} failed.", job.Id);
        }
        finally
        {
            if (!string.IsNullOrWhiteSpace(outputPath))
            {
                try
                {
                    var directory = Path.GetDirectoryName(outputPath);
                    if (File.Exists(outputPath)) File.Delete(outputPath);
                    if (!string.IsNullOrWhiteSpace(directory) && Directory.Exists(directory)) Directory.Delete(directory, true);
                }
                catch { }
            }
        }
    }

    private async Task PersistArtifactAsync(ApplicationDbContext db, ModelVersion version, string path, CancellationToken ct)
    {
        var chunkSize = configuration.GetValue("FileStorage:ModelChunkSizeMb", 10) * 1024 * 1024;
        if (chunkSize <= 0) chunkSize = 10 * 1024 * 1024;
        var info = new FileInfo(path);
        string fileHash;
        await using (var stream = File.OpenRead(path))
        {
            using var sha = SHA256.Create();
            fileHash = Convert.ToHexString(await sha.ComputeHashAsync(stream, ct)).ToLowerInvariant();
        }
        var totalChunks = (int)Math.Ceiling(info.Length / (double)chunkSize);
        var artifact = ModelArtifact.Create(version.Id, info.Name, "application/octet-stream", info.Length, fileHash, totalChunks);
        db.ModelArtifacts.Add(artifact);
        await db.SaveChangesAsync(ct);

        await using var input = File.OpenRead(path);
        var buffer = new byte[chunkSize];
        for (var index = 0; index < totalChunks; index++)
        {
            var read = 0;
            while (read < buffer.Length)
            {
                var count = await input.ReadAsync(buffer.AsMemory(read, buffer.Length - read), ct);
                if (count == 0) break;
                read += count;
            }
            var data = buffer[..read].ToArray();
            var hash = Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
            db.ModelArtifactChunks.Add(ModelArtifactChunk.Create(artifact.Id, index, data, hash));
            await db.SaveChangesAsync(ct);
            if (read < buffer.Length) break;
        }
        artifact.Complete();
        version.MarkReady(info.Length, fileHash, info.Extension.TrimStart('.'));
        await db.SaveChangesAsync(ct);
    }
}
