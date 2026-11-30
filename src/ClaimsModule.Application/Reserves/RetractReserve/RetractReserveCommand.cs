using ClaimsModule.Application.Messaging;

namespace ClaimsModule.Application.Reserves.RetractReserve;

/// <summary>
/// The submitter withdraws their own pending reserve transaction, which sets it to Cancelled (spec 6.4, 10.2). A pending
/// transaction can't be edited; to change it, retract it and submit a new one.
/// </summary>
public sealed record RetractReserveCommand(Guid ClaimId, Guid TransactionId) : ICommand<ReserveTransactionDto>;
