using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Reserves.Enums;

namespace ClaimsModule.Domain.Reserves.Events;

/// <summary>A reserve transaction was submitted (audit <c>RESERVE_CREATED</c>). An auto-approved one also raises <see cref="ReserveTransactionAutoApproved"/>.</summary>
/// <param name="ClaimId">The claim.</param>
/// <param name="ReserveComponentId">The component.</param>
/// <param name="TransactionId">The new transaction.</param>
/// <param name="ComponentType">The component type.</param>
/// <param name="TransactionType">Add, Adjust or Reverse.</param>
/// <param name="Amount">The change.</param>
/// <param name="Currency">The currency of the amount.</param>
/// <param name="RequiredAuthority">Who must approve it.</param>
/// <param name="SubmittedByUserId">The submitter.</param>
/// <param name="ExceedsClaimLimit">It would take the claim above $10M without an override (BR-R-05).</param>
/// <param name="OccurredAt">When it was submitted (UTC).</param>
public sealed record ReserveTransactionSubmitted(
    Guid ClaimId,
    Guid ReserveComponentId,
    Guid TransactionId,
    ReserveComponentType ComponentType,
    ReserveTransactionType TransactionType,
    decimal Amount,
    string Currency,
    RequiredAuthority RequiredAuthority,
    Guid SubmittedByUserId,
    bool ExceedsClaimLimit,
    DateTimeOffset OccurredAt) : IDomainEvent;
