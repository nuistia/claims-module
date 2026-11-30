using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Claims.Enums;

namespace ClaimsModule.Application.Claims.ChangeStatus;

/// <summary>
/// Moves a claim to another status along the state machine (spec 4.2, BR-ST-01 to BR-ST-04). Asking for
/// <see cref="ClaimStatus.Reopened"/> reopens a Closed claim straight to Open.
/// </summary>
/// <param name="ClaimId">The claim.</param>
/// <param name="TargetStatus">The status asked for. Nullable so a missing value reaches the validator (422).</param>
/// <param name="Reason">The closure, withdrawal or reopen reason.</param>
/// <param name="ConfirmOpenReserves">Confirms closing a claim whose reserves still hold a balance (CC-04).</param>
public sealed record ChangeClaimStatusCommand(
    Guid ClaimId, ClaimStatus? TargetStatus, string? Reason, bool ConfirmOpenReserves) : ICommand;
