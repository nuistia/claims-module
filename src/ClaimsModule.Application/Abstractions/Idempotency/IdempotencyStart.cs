namespace ClaimsModule.Application.Abstractions.Idempotency;

/// <summary>The result of <see cref="IIdempotencyStore.BeginAsync"/>.</summary>
/// <param name="Outcome">What the store found.</param>
/// <param name="RecordId">The claimed record, for <see cref="IdempotencyOutcome.Started"/>.</param>
/// <param name="Response">The stored response, for <see cref="IdempotencyOutcome.Replay"/>.</param>
public sealed record IdempotencyStart(IdempotencyOutcome Outcome, Guid? RecordId = null, StoredResponse? Response = null)
{
    public static IdempotencyStart Started(Guid recordId) => new(IdempotencyOutcome.Started, recordId);

    public static IdempotencyStart Replay(StoredResponse response) => new(IdempotencyOutcome.Replay, Response: response);

    public static IdempotencyStart InProgress { get; } = new(IdempotencyOutcome.InProgress);

    public static IdempotencyStart Mismatch { get; } = new(IdempotencyOutcome.Mismatch);
}
