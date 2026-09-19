using AiChatbot.Application;
using AiChatbot.Infrastructure;
using AiChatbot.Persistence;
using AiChatbot.Worker.Workers;

using Serilog;

var builder =
    Host.CreateApplicationBuilder(
        args);

// =============================================================
// Serilog
// =============================================================

Log.Logger =
    new LoggerConfiguration()
        .ReadFrom.Configuration(
            builder.Configuration)
        .CreateLogger();

builder.Services.AddSerilog();

// =============================================================
// Application
// =============================================================

builder.Services
    .AddApplicationServices();

// =============================================================
// Persistence
// =============================================================

builder.Services
    .AddPersistenceServices(
        builder.Configuration);

// =============================================================
// Infrastructure
// =============================================================

builder.Services
    .AddInfrastructureServices(
        builder.Configuration);

// =============================================================
// Background workers
// =============================================================

builder.Services
    .AddHostedService<
        DocumentProcessingWorker>();

builder.Services
    .AddHostedService<
        TrainingJobWorker>();

// =============================================================
// Build
// =============================================================

var host =
    builder.Build();

// =============================================================
// Start
// =============================================================

try
{
    Log.Information(
        "Starting AiChatbot Worker.");

    await host.RunAsync();
}
catch (Exception exception)
{
    Log.Fatal(
        exception,
        "AiChatbot Worker terminated unexpectedly.");

    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}