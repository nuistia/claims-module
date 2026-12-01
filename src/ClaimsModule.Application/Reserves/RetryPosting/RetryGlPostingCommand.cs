using ClaimsModule.Application.Messaging;

namespace ClaimsModule.Application.Reserves.RetryPosting;

/// <summary>
/// Queues a failed GL posting again (spec 11.3: the retry button on a Failed posting). Any signed-in user of the
/// organisation may retry: the transaction is already approved, and only its posting runs again (decisions.md B23).
/// The job is queued after the commit with the same idempotency key.
/// </summary>
public sealed record RetryGlPostingCommand(Guid ClaimId, Guid TransactionId) : ICommand<ReserveTransactionDto>;
