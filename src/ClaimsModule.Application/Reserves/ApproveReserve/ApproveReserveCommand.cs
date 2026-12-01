using ClaimsModule.Application.Messaging;

namespace ClaimsModule.Application.Reserves.ApproveReserve;

/// <summary>
/// Approves a pending reserve transaction (spec 6.4, 10.2). The API lets only Supervisors and Managers call it; the
/// domain checks the amount against the approver's role (BR-R-02), self-approval (BR-R-03), the balance and the
/// $10M cap (BR-R-05).
/// </summary>
public sealed record ApproveReserveCommand(Guid ClaimId, Guid TransactionId) : ICommand<ReserveTransactionDto>;
