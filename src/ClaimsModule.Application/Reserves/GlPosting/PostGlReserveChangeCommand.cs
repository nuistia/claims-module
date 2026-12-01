using ClaimsModule.Application.Messaging;

namespace ClaimsModule.Application.Reserves.GlPosting;

/// <summary>
/// Simulates the GL posting of one approved reserve transaction (spec 6.5, 12.1). Sent by the GL posting job.
/// Re-entrant: running it again for a posted transaction changes nothing (BR-R-06).
/// </summary>
/// <param name="ReserveTransactionId">The transaction to post.</param>
/// <param name="ClaimId">Its claim.</param>
/// <param name="IdempotencyKey">Must match the transaction's key.</param>
/// <param name="JobId">The Hangfire job id, stored in <c>PostingJobId</c>; null when run outside Hangfire.</param>
/// <returns>True when this run posted the transaction; false when it was already posted or is not waiting to post.</returns>
public sealed record PostGlReserveChangeCommand(Guid ReserveTransactionId, Guid ClaimId, string IdempotencyKey, string? JobId)
    : ICommand<bool>;
