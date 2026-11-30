using ClaimsModule.Application.Messaging;

namespace ClaimsModule.Application.Reserves.GlPosting;

/// <summary>
/// Records that the GL posting job failed after all its retries: <c>PostingStatus = Failed</c> and a
/// <c>GL_POSTING_FAILED</c> entry with the reason (spec 12.1, failure handling). Re-entrant like the posting itself.
/// </summary>
/// <param name="ReserveTransactionId">The transaction whose posting failed.</param>
/// <param name="ClaimId">Its claim.</param>
/// <param name="IdempotencyKey">Must match the transaction's key.</param>
/// <param name="JobId">The failed Hangfire job's id.</param>
/// <param name="Reason">The last exception's message.</param>
/// <returns>True when this run recorded the failure; false when the transaction was no longer waiting to post.</returns>
public sealed record RecordGlPostingFailureCommand(
    Guid ReserveTransactionId, Guid ClaimId, string IdempotencyKey, string? JobId, string Reason) : ICommand<bool>;
