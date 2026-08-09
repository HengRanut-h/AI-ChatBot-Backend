using AiChatbot.Application.Common.Exceptions;
using AiChatbot.Application.Common.Models;
using AiChatbot.Domain.Modules.Administration.Entities;
using AiChatbot.Domain.Modules.Administration.Enums;
using AiChatbot.Persistence;

using FluentValidation;

using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;

namespace AiChatbot.Api.ExceptionHandling;

public sealed class GlobalExceptionHandler(
    ILogger<GlobalExceptionHandler> logger,
    IServiceScopeFactory scopeFactory,
    IHostEnvironment environment)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext context,
        Exception exception,
        CancellationToken cancellationToken)
    {
        // =====================================================
        // 1. LOG ERROR
        // =====================================================

        logger.LogError(
            exception,
            "Unhandled request error for {Method} {Path}. TraceId: {TraceId}",
            context.Request.Method,
            context.Request.Path,
            context.TraceIdentifier);

        // =====================================================
        // 2. MAP EXCEPTION
        // =====================================================

        var (statusCode, message, errors) = Map(exception);

        // =====================================================
        // 3. PREPARE RESPONSE
        // =====================================================

        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json";

        var payload = ApiResponse<object>.Fail(
            message,
            errors,
            context.TraceIdentifier);

        // =====================================================
        // 4. WRITE RESPONSE
        // =====================================================

        await context.Response.WriteAsJsonAsync(
            payload,
            cancellationToken);

        // =====================================================
        // 5. SAVE SYSTEM LOG
        // =====================================================

        await PersistSystemLogAsync(
            context,
            exception,
            statusCode,
            cancellationToken);

        return true;
    }

    // =========================================================
    // EXCEPTION MAPPING
    // =========================================================

    private static (
        int StatusCode,
        string Message,
        object? Errors)
        Map(Exception exception)
    {
        return exception switch
        {
            // =================================================
            // VALIDATION
            // =================================================

            ValidationException validation =>
                (
                    StatusCodes.Status400BadRequest,
                    "Validation failed.",
                    ToValidationErrors(validation)
                ),

            // =================================================
            // BAD REQUEST
            // =================================================

            ArgumentException =>
                (
                    StatusCodes.Status400BadRequest,
                    exception.Message,
                    null
                ),

            BadHttpRequestException =>
                (
                    StatusCodes.Status400BadRequest,
                    "The request is invalid.",
                    null
                ),

            // =================================================
            // AUTHENTICATION
            // =================================================

            UnauthorizedException =>
                (
                    StatusCodes.Status401Unauthorized,
                    exception.Message,
                    null
                ),

            UnauthorizedAccessException =>
                (
                    StatusCodes.Status401Unauthorized,
                    exception.Message,
                    null
                ),

            // =================================================
            // AUTHORIZATION
            // =================================================

            ForbiddenException =>
                (
                    StatusCodes.Status403Forbidden,
                    exception.Message,
                    null
                ),

            // =================================================
            // NOT FOUND
            // =================================================

            NotFoundException =>
                (
                    StatusCodes.Status404NotFound,
                    exception.Message,
                    null
                ),

            KeyNotFoundException =>
                (
                    StatusCodes.Status404NotFound,
                    exception.Message,
                    null
                ),

            // =================================================
            // CONFLICT
            // =================================================

            ConflictException =>
                (
                    StatusCodes.Status409Conflict,
                    exception.Message,
                    null
                ),

            DbUpdateConcurrencyException =>
                (
                    StatusCodes.Status409Conflict,
                    "The resource was modified by another request. Please reload and try again.",
                    null
                ),

            // =================================================
            // FILE UPLOAD
            // =================================================

            FileUploadException =>
                (
                    StatusCodes.Status422UnprocessableEntity,
                    exception.Message,
                    null
                ),

            // =================================================
            // TRAINING
            // =================================================

            TrainingException =>
                (
                    StatusCodes.Status422UnprocessableEntity,
                    exception.Message,
                    null
                ),

            // =================================================
            // DOCUMENT PROCESSING
            // =================================================

            DocumentProcessingException =>
                (
                    StatusCodes.Status422UnprocessableEntity,
                    exception.Message,
                    null
                ),

            // =================================================
            // AI MODEL
            // =================================================

            ModelNotAvailableException =>
                (
                    StatusCodes.Status503ServiceUnavailable,
                    exception.Message,
                    null
                ),

            ModelGenerationException =>
                (
                    StatusCodes.Status503ServiceUnavailable,
                    "AI generation failed.",
                    null
                ),

            // =================================================
            // DATABASE
            // =================================================

            DbUpdateException =>
                (
                    StatusCodes.Status500InternalServerError,
                    "A database operation failed.",
                    null
                ),

            // =================================================
            // DEFAULT
            // =================================================

            _ =>
                (
                    StatusCodes.Status500InternalServerError,
                    "An unexpected server error occurred.",
                    null
                )
        };
    }

    // =========================================================
    // VALIDATION ERROR FORMAT
    // =========================================================

    private static Dictionary<string, string[]> ToValidationErrors(
        ValidationException validation)
    {
        return validation.Errors
            .Where(error => error is not null)
            .GroupBy(error =>
                string.IsNullOrWhiteSpace(error.PropertyName)
                    ? "request"
                    : error.PropertyName)
            .ToDictionary(
                group => ToCamelCase(group.Key),
                group => group
                    .Select(error => error.ErrorMessage)
                    .Where(message =>
                        !string.IsNullOrWhiteSpace(message))
                    .Distinct()
                    .ToArray());
    }

    // =========================================================
    // CAMEL CASE
    // =========================================================

    private static string ToCamelCase(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        if (char.IsLower(value[0]))
        {
            return value;
        }

        return char.ToLowerInvariant(value[0]) + value[1..];
    }

    // =========================================================
    // SAVE ERROR TO MYSQL
    // =========================================================

    private async Task PersistSystemLogAsync(
        HttpContext context,
        Exception exception,
        int statusCode,
        CancellationToken cancellationToken)
    {
        try
        {
            using var scope =
                scopeFactory.CreateScope();

            var db =
                scope.ServiceProvider
                    .GetRequiredService<ApplicationDbContext>();

            var stackTrace =
                environment.IsDevelopment()
                    ? exception.ToString()
                    : null;

            var systemLog =
                SystemLog.Create(
                    SystemLogLevel.Error,
                    exception.GetType().Name,
                    exception.Message,
                    stackTrace,
                    context.TraceIdentifier,
                    context.Request.Path.Value,
                    context.Request.Method,
                    statusCode);

            db.SystemLogs.Add(systemLog);

            await db.SaveChangesAsync(
                cancellationToken);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            logger.LogDebug(
                "System log persistence was cancelled. TraceId: {TraceId}",
                context.TraceIdentifier);
        }
        catch (Exception logException)
        {
            // Logging failure must never replace
            // the original API exception response.

            logger.LogWarning(
                logException,
                "Could not persist SystemLog for TraceId {TraceId}.",
                context.TraceIdentifier);
        }
    }
}