using System.Collections.Concurrent;

namespace AiChatbot.Api.Hubs;

/// <summary>
/// Stores active AI generation cancellation operations.
///
/// Each generation has:
/// - OperationId
/// - UserId
/// - CancellationTokenSource
///
/// The registry allows:
/// - creating an operation
/// - cancelling an operation
/// - checking ownership
/// - removing completed operations
///
/// Registered as Singleton because multiple SignalR hub/controller
/// instances must access the same active generation operations.
/// </summary>
public sealed class GenerationCancellationRegistry
{
    private readonly ConcurrentDictionary<string, GenerationRegistration>
        _registrations = new(StringComparer.Ordinal);

    private readonly ILogger<GenerationCancellationRegistry> _logger;

    public GenerationCancellationRegistry(
        ILogger<GenerationCancellationRegistry> logger)
    {
        _logger = logger;
    }

    // =========================================================
    // CREATE
    // =========================================================

    /// <summary>
    /// Creates and registers a cancellation token source
    /// for an AI generation operation.
    /// </summary>
    public CancellationTokenSource Create(
        string operationId,
        Guid userId,
        CancellationToken connectionCancellationToken = default)
    {
        // -----------------------------------------------------
        // 1. Validate operation ID
        // -----------------------------------------------------

        if (string.IsNullOrWhiteSpace(operationId))
        {
            throw new ArgumentException(
                "Operation ID is required.",
                nameof(operationId));
        }

        // -----------------------------------------------------
        // 2. Validate user ID
        // -----------------------------------------------------

        if (userId == Guid.Empty)
        {
            throw new ArgumentException(
                "User ID cannot be empty.",
                nameof(userId));
        }

        // -----------------------------------------------------
        // 3. Remove an old registration if same ID somehow exists
        // -----------------------------------------------------

        Remove(operationId);

        // -----------------------------------------------------
        // 4. Create CancellationTokenSource
        // -----------------------------------------------------

        CancellationTokenSource cancellationTokenSource;

        if (connectionCancellationToken.CanBeCanceled)
        {
            cancellationTokenSource =
                CancellationTokenSource.CreateLinkedTokenSource(
                    connectionCancellationToken);
        }
        else
        {
            cancellationTokenSource =
                new CancellationTokenSource();
        }

        // -----------------------------------------------------
        // 5. Create registration
        // -----------------------------------------------------

        var registration =
            new GenerationRegistration(
                userId,
                cancellationTokenSource,
                DateTimeOffset.UtcNow);

        // -----------------------------------------------------
        // 6. Store registration
        // -----------------------------------------------------

        if (!_registrations.TryAdd(
                operationId,
                registration))
        {
            cancellationTokenSource.Dispose();

            throw new InvalidOperationException(
                $"Could not register AI generation operation '{operationId}'.");
        }

        _logger.LogDebug(
            "Registered AI generation operation. OperationId: {OperationId}, UserId: {UserId}",
            operationId,
            userId);

        // -----------------------------------------------------
        // 7. Return CTS
        // -----------------------------------------------------

        return cancellationTokenSource;
    }

    // =========================================================
    // CANCEL
    // =========================================================

    /// <summary>
    /// Cancels an AI generation operation.
    ///
    /// Important:
    /// UserId must match the owner of the operation.
    /// This prevents one user from cancelling another user's request.
    /// </summary>
    public bool Cancel(
        string operationId,
        Guid userId)
    {
        // -----------------------------------------------------
        // 1. Validate input
        // -----------------------------------------------------

        if (string.IsNullOrWhiteSpace(operationId))
        {
            return false;
        }

        if (userId == Guid.Empty)
        {
            return false;
        }

        // -----------------------------------------------------
        // 2. Find registration
        // -----------------------------------------------------

        if (!_registrations.TryGetValue(
                operationId,
                out var registration))
        {
            _logger.LogDebug(
                "Could not cancel generation because operation was not found. OperationId: {OperationId}, UserId: {UserId}",
                operationId,
                userId);

            return false;
        }

        // -----------------------------------------------------
        // 3. Validate ownership
        // -----------------------------------------------------

        if (registration.UserId != userId)
        {
            _logger.LogWarning(
                "User attempted to cancel generation owned by another user. OperationId: {OperationId}, RequestedUserId: {RequestedUserId}, OwnerUserId: {OwnerUserId}",
                operationId,
                userId,
                registration.UserId);

            return false;
        }

        // -----------------------------------------------------
        // 4. Already cancelled
        // -----------------------------------------------------

        if (registration.CancellationTokenSource
            .IsCancellationRequested)
        {
            return true;
        }

        // -----------------------------------------------------
        // 5. Cancel
        // -----------------------------------------------------

        try
        {
            registration.CancellationTokenSource.Cancel();

            _logger.LogInformation(
                "AI generation cancellation requested. OperationId: {OperationId}, UserId: {UserId}",
                operationId,
                userId);

            return true;
        }
        catch (ObjectDisposedException)
        {
            // Operation finished between lookup and cancellation.

            _logger.LogDebug(
                "Generation cancellation token was already disposed. OperationId: {OperationId}",
                operationId);

            return false;
        }
    }

    // =========================================================
    // REMOVE
    // =========================================================

    /// <summary>
    /// Removes an operation from the registry.
    ///
    /// Notice:
    /// This method does NOT dispose the CTS because ChatHub currently
    /// calls generationCts.Dispose() after Remove().
    /// </summary>
    public bool Remove(
        string operationId)
    {
        if (string.IsNullOrWhiteSpace(operationId))
        {
            return false;
        }

        if (!_registrations.TryRemove(
                operationId,
                out var registration))
        {
            return false;
        }

        _logger.LogDebug(
            "Removed AI generation operation. OperationId: {OperationId}, UserId: {UserId}",
            operationId,
            registration.UserId);

        return true;
    }

    // =========================================================
    // EXISTS
    // =========================================================

    /// <summary>
    /// Checks whether an operation currently exists.
    /// </summary>
    public bool Exists(
        string operationId)
    {
        if (string.IsNullOrWhiteSpace(operationId))
        {
            return false;
        }

        return _registrations.ContainsKey(
            operationId);
    }

    // =========================================================
    // EXISTS FOR USER
    // =========================================================

    /// <summary>
    /// Checks whether an operation exists and belongs
    /// to the specified user.
    /// </summary>
    public bool Exists(
        string operationId,
        Guid userId)
    {
        if (string.IsNullOrWhiteSpace(operationId))
        {
            return false;
        }

        if (userId == Guid.Empty)
        {
            return false;
        }

        return _registrations.TryGetValue(
                   operationId,
                   out var registration)
               &&
               registration.UserId == userId;
    }

    // =========================================================
    // GET TOKEN
    // =========================================================

    /// <summary>
    /// Gets the cancellation token for an operation
    /// only when the operation belongs to the requested user.
    /// </summary>
    public bool TryGetToken(
        string operationId,
        Guid userId,
        out CancellationToken cancellationToken)
    {
        cancellationToken = default;

        if (string.IsNullOrWhiteSpace(operationId))
        {
            return false;
        }

        if (userId == Guid.Empty)
        {
            return false;
        }

        if (!_registrations.TryGetValue(
                operationId,
                out var registration))
        {
            return false;
        }

        if (registration.UserId != userId)
        {
            return false;
        }

        cancellationToken =
            registration.CancellationTokenSource.Token;

        return true;
    }

    // =========================================================
    // GET OPERATION COUNT
    // =========================================================

    /// <summary>
    /// Returns number of currently active AI generations.
    /// Useful for diagnostics/admin monitoring.
    /// </summary>
    public int Count =>
        _registrations.Count;

    // =========================================================
    // GET USER OPERATION COUNT
    // =========================================================

    /// <summary>
    /// Returns the number of active generations
    /// owned by a specific user.
    /// </summary>
    public int CountForUser(
        Guid userId)
    {
        if (userId == Guid.Empty)
        {
            return 0;
        }

        return _registrations.Values.Count(
            registration =>
                registration.UserId == userId);
    }

    // =========================================================
    // CANCEL ALL FOR USER
    // =========================================================

    /// <summary>
    /// Cancels every active generation owned by a user.
    ///
    /// This can be useful for:
    /// - logout
    /// - account disable
    /// - admin operation
    /// </summary>
    public int CancelAllForUser(
        Guid userId)
    {
        if (userId == Guid.Empty)
        {
            return 0;
        }

        var cancelled = 0;

        foreach (var item in _registrations)
        {
            if (item.Value.UserId != userId)
            {
                continue;
            }

            try
            {
                if (!item.Value
                    .CancellationTokenSource
                    .IsCancellationRequested)
                {
                    item.Value
                        .CancellationTokenSource
                        .Cancel();
                }

                cancelled++;
            }
            catch (ObjectDisposedException)
            {
                // Ignore because operation already finished.
            }
        }

        if (cancelled > 0)
        {
            _logger.LogInformation(
                "Cancelled all AI generation operations for user. UserId: {UserId}, Count: {Count}",
                userId,
                cancelled);
        }

        return cancelled;
    }

    // =========================================================
    // REGISTRATION
    // =========================================================

    /// <summary>
    /// Internal information stored for each AI generation.
    /// </summary>
    private sealed record GenerationRegistration(
        Guid UserId,
        CancellationTokenSource CancellationTokenSource,
        DateTimeOffset CreatedAtUtc);
}