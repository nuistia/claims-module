using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Reserves.Enums;

namespace ClaimsModule.Application.Reserves.SubmitReserve;

/// <summary>
/// Opens or changes a reserve component (spec 10.2: <c>{ component, amount, changeReason, transactionType }</c>). The
/// first Add on a component type opens it; Adjust and Reverse need an opened component (decisions.md B22). Within
/// the auto-approval limit the transaction is approved at once; above it, it waits for a Supervisor or Manager.
/// </summary>
/// <param name="ClaimId">The claim.</param>
/// <param name="Component">The component type.</param>
/// <param name="Amount">The change; left out for a Reverse, which reverses the whole balance (decisions.md B20).</param>
/// <param name="ChangeReason">Why the reserve changes.</param>
/// <param name="TransactionType">Add when left out.</param>
public sealed record SubmitReserveCommand(
    Guid ClaimId,
    ReserveComponentType? Component,
    decimal? Amount,
    string? ChangeReason,
    ReserveTransactionType? TransactionType = null) : ICommand<ReserveSubmissionDto>
{
    public ReserveTransactionType TransactionTypeOrDefault => TransactionType ?? ReserveTransactionType.Add;
}
