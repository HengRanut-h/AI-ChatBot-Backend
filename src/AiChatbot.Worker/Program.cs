using AiChatbot.Application;
using AiChatbot.Infrastructure;
using AiChatbot.Persistence;
using AiChatbot.Worker.Workers;
using Serilog;

var builder = Host.CreateApplicationBuilder(args);

Log.Logger = new LoggerConfiguration().ReadFrom.Configuration(builder.Configuration).CreateLogger();
builder.Services.AddSerilog();
builder.Services.AddApplicationServices();
builder.Services.AddPersistenceServices(builder.Configuration);
builder.Services.AddInfrastructureServices(builder.Configuration);
builder.Services.AddHostedService<DocumentProcessingWorker>();
builder.Services.AddHostedService<TrainingJobWorker>();

var host = builder.Build();
await host.RunAsync();
