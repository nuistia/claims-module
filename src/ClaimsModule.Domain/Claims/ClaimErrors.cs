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
}
