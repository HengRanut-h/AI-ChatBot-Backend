using System.Text;
using System.Threading.RateLimiting;

using AiChatbot.Api.ExceptionHandling;
using AiChatbot.Api.Hubs;
using AiChatbot.Api.Middleware;
using AiChatbot.Api.Services;

using AiChatbot.Application;
using AiChatbot.Application.Abstractions.Knowledge;
using AiChatbot.Application.Common.Security;

using AiChatbot.Infrastructure;
using AiChatbot.Infrastructure.Authentication;

using AiChatbot.Persistence;
using AiChatbot.Persistence.Seeding;

using Asp.Versioning;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

using Serilog;

var builder = WebApplication.CreateBuilder(args);

// =========================================================
// 1. SERILOG
// =========================================================

builder.Host.UseSerilog(
    (context, services, configuration) =>
    {
        configuration
            .ReadFrom.Configuration(
                context.Configuration)
            .ReadFrom.Services(
                services);
    });

// =========================================================
// 2. APPLICATION LAYERS
// =========================================================

builder.Services.AddApplicationServices();

builder.Services.AddPersistenceServices(
    builder.Configuration);

builder.Services.AddInfrastructureServices(
    builder.Configuration);

// =========================================================
// 3. API SERVICES
// =========================================================

builder.Services.AddControllers();

builder.Services.AddHttpContextAccessor();

builder.Services.AddProblemDetails();

builder.Services.AddExceptionHandler<
    GlobalExceptionHandler>();

builder.Services.AddResponseCompression();

// =========================================================
// 4. APPLICATION / API SERVICES
// =========================================================

// ---------------------------------------------------------
// Knowledge Search / RAG
// ---------------------------------------------------------

builder.Services.AddScoped<
    IKnowledgeSearchService,
    KnowledgeSearchService>();

// ---------------------------------------------------------
// FEATURE GATE
// ---------------------------------------------------------
//
// Used by:
// - AuthController
// - ChatHub
// - possibly other controllers
//
// Scoped is correct because FeatureGate normally reads
// FeatureFlags using ApplicationDbContext, which is scoped.
//
// ---------------------------------------------------------

builder.Services.AddScoped<
    FeatureGate>();

// ---------------------------------------------------------
// AI GENERATION CANCELLATION REGISTRY
// ---------------------------------------------------------
//
// This must be Singleton.
//
// Generate() may register an operation in one SignalR
// hub invocation and StopGeneration() may execute in another.
// Both calls need access to the same registry.
//
// ---------------------------------------------------------

builder.Services.AddSingleton<
    GenerationCancellationRegistry>();

// =========================================================
// 5. API VERSIONING
// =========================================================

builder.Services
    .AddApiVersioning(
        options =>
        {
            options.DefaultApiVersion =
                new ApiVersion(
                    1,
                    0);

            options.AssumeDefaultVersionWhenUnspecified =
                true;

            options.ReportApiVersions =
                true;

            options.ApiVersionReader =
                new UrlSegmentApiVersionReader();
        })
    .AddMvc()
    .AddApiExplorer(
        options =>
        {
            options.GroupNameFormat =
                "'v'VVV";

            options.SubstituteApiVersionInUrl =
                true;
        });

// =========================================================
// 6. JWT CONFIGURATION
// =========================================================

var jwt =
    builder.Configuration
        .GetSection(
            JwtOptions.SectionName)
        .Get<JwtOptions>()
    ?? throw new InvalidOperationException(
        $"JWT configuration section '{JwtOptions.SectionName}' was not found.");

// ---------------------------------------------------------
// Validate JWT configuration
// ---------------------------------------------------------

if (string.IsNullOrWhiteSpace(
        jwt.SecretKey))
{
    throw new InvalidOperationException(
        "JWT SecretKey is missing.");
}

if (string.IsNullOrWhiteSpace(
        jwt.Issuer))
{
    throw new InvalidOperationException(
        "JWT Issuer is missing.");
}

if (string.IsNullOrWhiteSpace(
        jwt.Audience))
{
    throw new InvalidOperationException(
        "JWT Audience is missing.");
}

// =========================================================
// 7. AUTHENTICATION
// =========================================================

builder.Services
    .AddAuthentication(
        options =>
        {
            options.DefaultAuthenticateScheme =
                JwtBearerDefaults.AuthenticationScheme;

            options.DefaultChallengeScheme =
                JwtBearerDefaults.AuthenticationScheme;

            options.DefaultScheme =
                JwtBearerDefaults.AuthenticationScheme;
        })
    .AddJwtBearer(
        options =>
        {
            options.RequireHttpsMetadata =
                false;

            options.SaveToken =
                true;

            options.TokenValidationParameters =
                new TokenValidationParameters
                {
                    ValidateIssuer =
                        true,

                    ValidIssuer =
                        jwt.Issuer,

                    ValidateAudience =
                        true,

                    ValidAudience =
                        jwt.Audience,

                    ValidateIssuerSigningKey =
                        true,

                    IssuerSigningKey =
                        new SymmetricSecurityKey(
                            Encoding.UTF8.GetBytes(
                                jwt.SecretKey)),

                    ValidateLifetime =
                        true,

                    ClockSkew =
                        TimeSpan.FromSeconds(
                            30)
                };

            // =================================================
            // SignalR JWT authentication
            // =================================================

            options.Events =
                new JwtBearerEvents
                {
                    OnMessageReceived =
                        context =>
                        {
                            var accessToken =
                                context.Request
                                    .Query[
                                        "access_token"];

                            var path =
                                context.HttpContext
                                    .Request
                                    .Path;

                            if (
                                !string.IsNullOrEmpty(
                                    accessToken)
                                &&
                                path.StartsWithSegments(
                                    "/chat-hub"))
                            {
                                context.Token =
                                    accessToken;
                            }

                            return Task.CompletedTask;
                        }
                };
        });

// =========================================================
// 8. AUTHORIZATION + PERMISSIONS
// =========================================================

builder.Services.AddAuthorization(
    options =>
    {
        foreach (
            var permission
            in Permissions.All)
        {
            options.AddPolicy(
                permission,
                policy =>
                {
                    policy
                        .RequireAuthenticatedUser()
                        .RequireClaim(
                            "permission",
                            permission);
                });
        }
    });

// =========================================================
// 9. CORS
// =========================================================

builder.Services.AddCors(
    options =>
    {
        options.AddPolicy(
            "Angular",
            policy =>
            {
                policy
                    .WithOrigins(
                        "http://localhost:4200")
                    .AllowAnyHeader()
                    .AllowAnyMethod()
                    .AllowCredentials();
            });
    });

// =========================================================
// 10. SIGNALR
// =========================================================

builder.Services.AddSignalR(
    options =>
    {
        options.MaximumParallelInvocationsPerClient =
            2;

        options.EnableDetailedErrors =
            builder.Environment
                .IsDevelopment();
    });

// =========================================================
// 11. RATE LIMITING
// =========================================================

builder.Services.AddRateLimiter(
    options =>
    {
        options.RejectionStatusCode =
            StatusCodes
                .Status429TooManyRequests;

        // -----------------------------------------------------
        // General API rate limiter
        // -----------------------------------------------------

        options.AddPolicy(
            "api",
            context =>
            {
                var partitionKey =
                    context.User
                        .Identity?
                        .Name
                    ??
                    context.Connection
                        .RemoteIpAddress?
                        .ToString()
                    ??
                    "anonymous";

                return RateLimitPartition
                    .GetFixedWindowLimiter(
                        partitionKey,
                        _ =>
                            new FixedWindowRateLimiterOptions
                            {
                                PermitLimit =
                                    120,

                                Window =
                                    TimeSpan.FromMinutes(
                                        1),

                                QueueLimit =
                                    0,

                                QueueProcessingOrder =
                                    QueueProcessingOrder
                                        .OldestFirst,

                                AutoReplenishment =
                                    true
                            });
            });

        // -----------------------------------------------------
        // Authentication rate limiter
        // -----------------------------------------------------

        options.AddPolicy(
            "auth",
            context =>
            {
                var partitionKey =
                    context.Connection
                        .RemoteIpAddress?
                        .ToString()
                    ??
                    "anonymous";

                return RateLimitPartition
                    .GetFixedWindowLimiter(
                        partitionKey,
                        _ =>
                            new FixedWindowRateLimiterOptions
                            {
                                PermitLimit =
                                    10,

                                Window =
                                    TimeSpan.FromMinutes(
                                        1),

                                QueueLimit =
                                    0,

                                QueueProcessingOrder =
                                    QueueProcessingOrder
                                        .OldestFirst,

                                AutoReplenishment =
                                    true
                            });
            });
    });

// =========================================================
// 12. HEALTH CHECKS
// =========================================================

builder.Services.AddHealthChecks();

// =========================================================
// 13. SWAGGER
// =========================================================

builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(
    options =>
    {
        options.SwaggerDoc(
            "v1",
            new OpenApiInfo
            {
                Title =
                    "AiChatbot API",

                Version =
                    "v1",

                Description =
                    "AI Chatbot REST API built with ASP.NET Core, Angular and MySQL.",

                Contact =
                    new OpenApiContact
                    {
                        Name =
                            "AiChatbot Development Team"
                    }
            });

        // -----------------------------------------------------
        // JWT Swagger Authorization
        // -----------------------------------------------------

        options.AddSecurityDefinition(
            "Bearer",
            new OpenApiSecurityScheme
            {
                Name =
                    "Authorization",

                Description =
                    "Enter JWT access token.",

                In =
                    ParameterLocation.Header,

                Type =
                    SecuritySchemeType.Http,

                Scheme =
                    "bearer",

                BearerFormat =
                    "JWT"
            });

        options.AddSecurityRequirement(
            new OpenApiSecurityRequirement
            {
                {
                    new OpenApiSecurityScheme
                    {
                        Reference =
                            new OpenApiReference
                            {
                                Type =
                                    ReferenceType
                                        .SecurityScheme,

                                Id =
                                    "Bearer"
                            }
                    },

                    Array.Empty<string>()
                }
            });
    });

// =========================================================
// BUILD APPLICATION
// =========================================================

var app =
    builder.Build();

// =========================================================
// 14. GLOBAL EXCEPTION HANDLING
// =========================================================

app.UseExceptionHandler();

// =========================================================
// 15. SERILOG REQUEST LOGGING
// =========================================================

app.UseSerilogRequestLogging();

// =========================================================
// 16. RESPONSE COMPRESSION
// =========================================================

app.UseResponseCompression();

// =========================================================
// 17. SWAGGER
// =========================================================

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();

    app.UseSwaggerUI(
        options =>
        {
            options.SwaggerEndpoint(
                "/swagger/v1/swagger.json",
                "AiChatbot API v1");

            options.RoutePrefix =
                "swagger";

            options.DocumentTitle =
                "AiChatbot API Documentation";

            options.DisplayRequestDuration();

            options.EnableDeepLinking();

            options.EnableFilter();
        });
}

// =========================================================
// 18. RATE LIMITER
// =========================================================

app.UseRateLimiter();

// =========================================================
// 19. CORS
// =========================================================

app.UseCors(
    "Angular");

// =========================================================
// 20. AUTHENTICATION
// =========================================================

app.UseAuthentication();

// =========================================================
// 21. AUTHORIZATION
// =========================================================

app.UseAuthorization();

// =========================================================
// 22. AUDIT MIDDLEWARE
// =========================================================

app.UseMiddleware<
    AuditMiddleware>();

// =========================================================
// 23. ROOT ENDPOINT
// =========================================================

app.MapGet(
        "/",
        () =>
            Results.Ok(
                new
                {
                    application =
                        "AiChatbot API",

                    status =
                        "Running",

                    version =
                        "v1",

                    swagger =
                        "/swagger",

                    health =
                        "/health",

                    signalRHub =
                        "/chat-hub"
                }))
    .AllowAnonymous();

// =========================================================
// 24. HEALTH CHECK ENDPOINTS
// =========================================================

// Full health check
app.MapHealthChecks(
    "/health");

// Liveness
app.MapHealthChecks(
    "/health/live",
    new Microsoft.AspNetCore.Diagnostics.HealthChecks
        .HealthCheckOptions
    {
        Predicate =
            _ => false
    });

// Readiness
app.MapHealthChecks(
    "/health/ready");

// =========================================================
// 25. CONTROLLERS
// =========================================================

app.MapControllers()
    .RequireRateLimiting(
        "api");

// =========================================================
// 26. SIGNALR CHAT HUB
// =========================================================

app.MapHub<ChatHub>(
    "/chat-hub");

// =========================================================
// 27. DATABASE INITIALIZATION / SEEDING
// =========================================================

using (var scope =
       app.Services.CreateScope())
{
    try
    {
        var initializer =
            scope.ServiceProvider
                .GetRequiredService<
                    DbInitializer>();

        await initializer
            .InitializeAsync();
    }
    catch (Exception exception)
    {
        Log.Fatal(
            exception,
            "Database initialization failed.");

        throw;
    }
}

// =========================================================
// 28. START APPLICATION
// =========================================================

try
{
    Log.Information(
        "Starting AiChatbot API");

    await app.RunAsync();
}
catch (Exception exception)
{
    Log.Fatal(
        exception,
        "AiChatbot API terminated unexpectedly.");
}
finally
{
    await Log.CloseAndFlushAsync();
}

// =========================================================
// INTEGRATION TEST SUPPORT
// =========================================================

public partial class Program
{
}