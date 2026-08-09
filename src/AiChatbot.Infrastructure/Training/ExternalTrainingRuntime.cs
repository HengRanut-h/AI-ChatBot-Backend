using System.Diagnostics;
using AiChatbot.Application.Abstractions.Training;
using Microsoft.Extensions.Configuration;

namespace AiChatbot.Infrastructure.Training;

public sealed class ExternalTrainingRuntime(IConfiguration configuration) : ITrainingRuntime
{
    public async Task<TrainingRuntimeResult> RunAsync(TrainingRuntimeRequest request, CancellationToken cancellationToken)
    {
        var executable = configuration["Training:ExecutablePath"];
        if (string.IsNullOrWhiteSpace(executable) || !File.Exists(executable))
        {
            return new TrainingRuntimeResult(
                false,
                null,
                "{}",
                "Training runtime is not configured. Set Training:ExecutablePath to your local training executable or script runner.");
        }

        var workDir = Path.Combine(Path.GetTempPath(), "aichatbot-training", request.JobId.ToString("N"));
        Directory.CreateDirectory(workDir);
        var datasetPath = Path.Combine(workDir, Path.GetFileName(request.DatasetFileName));
        await File.WriteAllBytesAsync(datasetPath, request.DatasetData, cancellationToken);

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = executable,
                WorkingDirectory = workDir,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            psi.ArgumentList.Add("--dataset");
            psi.ArgumentList.Add(datasetPath);
            psi.ArgumentList.Add("--job-id");
            psi.ArgumentList.Add(request.JobId.ToString());
            psi.Environment["AICHATBOT_TRAINING_CONFIG"] = request.ConfigurationJson;

            using var process = Process.Start(psi)
                ?? throw new InvalidOperationException("Training process could not start.");

            var outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);
            var output = await outputTask;
            var error = await errorTask;

            if (process.ExitCode != 0)
            {
                return new TrainingRuntimeResult(
                    false,
                    null,
                    "{}",
                    string.IsNullOrWhiteSpace(error) ? output : error);
            }

            var emittedPath = output
                .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault(line => line.StartsWith("AICHATBOT_OUTPUT_MODEL=", StringComparison.OrdinalIgnoreCase))?
                .Split('=', 2)[1]
                .Trim();

            string? durableOutputPath = null;
            if (!string.IsNullOrWhiteSpace(emittedPath))
            {
                if (!Path.IsPathRooted(emittedPath))
                    emittedPath = Path.Combine(workDir, emittedPath);

                if (File.Exists(emittedPath))
                {
                    var durableDir = Path.Combine(Path.GetTempPath(), "aichatbot-training-output", request.JobId.ToString("N"));
                    Directory.CreateDirectory(durableDir);
                    durableOutputPath = Path.Combine(durableDir, Path.GetFileName(emittedPath));
                    File.Copy(emittedPath, durableOutputPath, overwrite: true);
                }
            }

            return new TrainingRuntimeResult(
                true,
                durableOutputPath,
                System.Text.Json.JsonSerializer.Serialize(new { output }),
                null);
        }
        finally
        {
            try { Directory.Delete(workDir, recursive: true); } catch { }
        }
    }
}
