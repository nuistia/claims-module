namespace ClaimsModule.Persistence.Idempotency.Enums;

/// <summary>The life of an <see cref="IdempotentRequest"/> row.</summary>
internal enum IdempotentRequestStatus
{
    /// <summary>The key is claimed and the request is running (or the process stopped before it finished).</summary>
    InProgress,

    /// <summary>The request succeeded and its response is stored.</summary>
    Completed,
}
