namespace ClaimsModule.Application.Abstractions.Idempotency;

/// <summary>
/// Remembers write requests sent with an <c>Idempotency-Key</c> header, so a repeat returns the first response
/// instead of running again (spec 10; ARCHITECTURE.md, section 4.10; decisions.md B26).
/// </summary>
/// <remarks>
/// The key belongs to the signed-in user in their organisation. Each method runs in its own short transaction,
/// separate from the request's Unit of Work, so the record survives a retried or failed command.
/// </remarks>
public interface IIdempotencyStore
{
    /// <summary>
    /// Claims the key for this request. Exactly one of several concurrent requests with the same key gets
    /// <see cref="IdempotencyOutcome.Started"/>: the database's unique index decides, not a prior read.
    /// </summary>
    Task<IdempotencyStart> BeginAsync(string key, string requestHash, CancellationToken cancellationToken = default);

    /// <summary>Stores the successful response, so later repeats get it back.</summary>
    Task CompleteAsync(Guid recordId, StoredResponse response, CancellationToken cancellationToken = default);

    /// <summary>Frees the key after a failed request, so the client can fix the request and send it again.</summary>
    Task ReleaseAsync(Guid recordId, CancellationToken cancellationToken = default);
}
