namespace ClaimsModule.Application.Abstractions.Idempotency;

/// <summary>What <see cref="IIdempotencyStore.BeginAsync"/> found for a key.</summary>
public enum IdempotencyOutcome
{
    /// <summary>The key is new and now belongs to this request: run it.</summary>
    Started,

    /// <summary>The same request already succeeded: return its stored response.</summary>
    Replay,

    /// <summary>The same key is still being processed by another request.</summary>
    InProgress,

    /// <summary>The key was used for a different request (method, path or body).</summary>
    Mismatch,
}
