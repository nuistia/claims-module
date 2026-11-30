using ClaimsModule.Application.Messaging;

namespace ClaimsModule.Application.Reserves.RejectReserve;

/// <summary>
/// Rejects a pending reserve transaction with a reason (spec 6.4, 10.2; BR-R-04). It needs the same authority as
/// approving, and the submitter retracts instead (decisions.md B19).
/// </summary>
public sealed record RejectReserveCommand(Guid ClaimId, Guid TransactionId, string? RejectionReason) : ICommand<ReserveTransactionDto>;
