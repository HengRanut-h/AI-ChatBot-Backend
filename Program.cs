using AiChatbot.Api.Data;
using AiChatbot.Api.Services;
using Microsoft.EntityFrameworkCore;
using AiChatbot.Api.Services.Artifacts;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

string aiBaseUrl =
    builder.Configuration["AiModel:BaseUrl"]
    ?? "http://127.0.0.1:8081/";

string mySqlConnection =
    builder.Configuration.GetConnectionString("MySql")
    ?? throw new InvalidOperationException(
        "MySQL connection string is missing."
    );

builder.Services.AddDbContext<AiChatDbContext>(options =>
{
    options.UseMySql(
        mySqlConnection,
        ServerVersion.AutoDetect(mySqlConnection)
    );
});
// ai
builder.Services.AddScoped<
    IArtifactStorageService,
    MySqlArtifactStorageService
>();

builder.Services.AddHttpClient<
    IChatModelService,
    LocalAiChatService
>(client =>
{
    client.BaseAddress = new Uri(aiBaseUrl);
    client.Timeout = TimeSpan.FromMinutes(5);
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("AngularClient", policy =>
    {
        policy
            .WithOrigins("http://localhost:4200")
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

var app = builder.Build();

app.UseCors("AngularClient");

app.MapGet("/", () => new
{
    message = "AiChatbot API is running.",
    database = "MySQL",
    chatEndpoint = "POST /api/chat"
});

app.MapControllers();

app.Run();