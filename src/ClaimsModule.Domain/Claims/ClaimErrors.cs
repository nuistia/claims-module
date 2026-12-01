using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Common.Results;

namespace ClaimsModule.Domain.Claims;

/// <summary>Expected failures of the Claim aggregate. The codes are stable; clients and tests may rely on them.</summary>
public static class ClaimErrors
{
    public static Error NotFound(Guid claimId) =>
        Error.NotFound("Claim.NotFound", $"Claim '{claimId}' was not found.");

    public static readonly Error PersonNameRequired = Error.Validation(
        "Claim.Party.PersonNameRequired", "A person party needs a first and last name.");

    public static readonly Error CompanyNameRequired = Error.Validation(
        "Claim.Party.CompanyNameRequired", "A company party needs a company name.");

    public static readonly Error PartyNotActive = Error.NotFound(
        "Claim.Party.NotActive", "The party is not active on this claim.");

    public static readonly Error LastClaimant = Error.BusinessRule(
        "Claim.Party.LastClaimant", "The last active Claimant cannot be removed; add another Claimant first.");

    public static readonly Error PolicyAlreadyLinked = Error.BusinessRule(
        "Claim.Policy.AlreadyLinked", "A policy is already linked to this claim.");

    public static readonly Error ValidationIssueNotFound = Error.NotFound(
        "Claim.ValidationIssue.NotFound", "The validation issue does not belong to this claim.");

    public static readonly Error ValidationIssueNotOpen = Error.BusinessRule(
        "Claim.ValidationIssue.NotOpen", "Only an open validation issue can be acknowledged or waived.");

    public static readonly Error CriticalIssueMustBeWaived = Error.BusinessRule(
        "Claim.ValidationIssue.CriticalMustBeWaived", "A Critical validation issue cannot be acknowledged; waive it with a reason instead.");

    public static readonly Error WarningCannotBeWaived = Error.BusinessRule(
        "Claim.ValidationIssue.WarningNotWaivable", "Only a Critical validation issue can be waived; acknowledge a warning instead.");

    public static readonly Error WaiveReasonRequired = Error.Validation(
        "Claim.ValidationIssue.WaiveReasonRequired", "A reason is required to waive a Critical validation issue.");

    public static readonly Error Locked = Error.BusinessRule(
        "Claim.Locked", "A Closed or Withdrawn claim can't be changed.");

    /// <summary>The target status isn't a valid next status (BR-ST-01). The message lists the valid ones.</summary>
    public static Error TransitionNotAllowed(ClaimStatus from, ClaimStatus to, IReadOnlyCollection<ClaimStatus> validNextStatuses)
    {
        ArgumentNullException.ThrowIfNull(validNextStatuses);

        var valid = validNextStatuses.Count == 0 ? "none" : string.Join(", ", validNextStatuses);
        return Error.BusinessRule(
                "Claim.Status.TransitionNotAllowed",
                $"Transition from {from} to {to} is not permitted. Valid next statuses: {valid}.")
            .ForField("TargetStatus");
    }

    /// <summary>BR-R-05: only a Manager may set the reserve limit override.</summary>
    public static readonly Error ReserveLimitOverrideRoleNotAllowed = Error.Forbidden(
        "Claim.ReserveLimitOverride.RoleNotAllowed", "Only a Manager can set the reserve limit override.");

    public static readonly Error TransitionRoleNotAllowed = Error.Forbidden(
        "Claim.Status.RoleNotAllowed", "Your role is not allowed to make this status change.");

    public static readonly Error StatusReasonRequired = Error.Validation(
        "Claim.Status.ReasonRequired", "A reason is required to withdraw or reopen a claim.").ForField("Reason");

    public static readonly Error OpenCriticalIssues = Error.BusinessRule(
        "Claim.Status.OpenCriticalIssues", "Claim cannot be opened while a Critical validation issue is unresolved and not waived.");

    public static readonly Error ClaimantRequiredToOpen = Error.BusinessRule(
        "Claim.Status.ClaimantRequired", "At least one Claimant party is required to open a claim.");

    public static readonly Error LossDateWarningNotAcknowledged = Error.BusinessRule(
        "Claim.Status.LossDateWarningOpen",
        "The warning 'Loss date is outside the policy effective period.' must be acknowledged before the claim is opened.");

    public static readonly Error ApprovedReserveRequired = Error.BusinessRule(
        "Claim.Status.ApprovedReserveRequired", "At least one approved reserve is required to move the claim to PendingPayment.");

    public static readonly Error PendingReservesBlockClosure = Error.BusinessRule(
        "Claim.Close.PendingReserves", "Claim cannot be closed — CC-01 (no reserve transactions pending approval) is not satisfied.");

    public static readonly Error CriticalIssuesBlockClosure = Error.BusinessRule(
        "Claim.Close.UnresolvedCriticalIssues", "Claim cannot be closed — CC-02 (no unresolved Critical validation issues) is not satisfied.");

    public static readonly Error ClaimantRequiredToClose = Error.BusinessRule(
        "Claim.Close.NoClaimant", "Claim cannot be closed — CC-03 (at least one Claimant party) is not satisfied.");

    public static readonly Error OpenReservesNotConfirmed = Error.BusinessRule(
        "Claim.Close.OpenReservesNotConfirmed",
        "Claim cannot be closed — CC-04 (open reserves confirmed with a justification note) is not satisfied. "
        + "Reserves still hold a balance; confirm the closure and give a reason.");
}
