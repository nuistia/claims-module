using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims.Events;

/// <summary>
/// The claim moved from one status to another (spec 4.2). A reopen raises two: Closed → Reopened, then Reopened → Open.
/// </summary>
/// <param name="ClaimId">The claim.</param>
/// <param name="OldStatus">The status before the change.</param>
/// <param name="NewStatus">The status after the change.</param>
/// <param name="Reason">The reason given with the change (closure, withdrawal or reopen reason), or null.</param>
/// <param name="OccurredAt">When the change happened (UTC).</param>
public sealed record ClaimStatusChanged(
    Guid ClaimId, ClaimStatus OldStatus, ClaimStatus NewStatus, string? Reason, DateTimeOffset OccurredAt) : IDomainEvent;
