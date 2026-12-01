using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.ReferenceData;

namespace ClaimsModule.Domain.Claims;

/// <summary>One state-level intake check (spec 5.4) and whether its finding holds for the given intake data.</summary>
/// <param name="Code">The validation issue code (<see cref="ValidationIssueCodes"/>).</param>
/// <param name="Severity">Critical blocks Draft to Open; Warning doesn't.</param>
/// <param name="Message">The issue's message.</param>
/// <param name="Holds">True when the finding applies, so an issue should be raised.</param>
public sealed record IntakeCheck(string Code, ValidationSeverity Severity, string Message, bool Holds);

/// <summary>
/// The state-level FNOL intake checks (spec 5.4), in one place: <see cref="Claim.RecordIntakeIssues"/>,
/// <see cref="Claim.RevalidateIntakeIssues"/> and the no-save intake check before Create Claim (decisions.md F2)
/// all use them, so the rules can't drift apart.
/// </summary>
public static class IntakeChecks
{
    /// <summary>
    /// Evaluates every intake check: no active claimant is Critical (BR-C-03, BR-P-01); no linked policy (BR-C-06),
    /// a loss date outside the policy period (BR-C-02) and no risk objects are Warnings.
    /// </summary>
    /// <param name="policy">The linked policy, or null when none is linked.</param>
    /// <param name="lossDate">The loss date.</param>
    /// <param name="hasActiveClaimant">Whether at least one active Claimant party exists.</param>
    /// <param name="hasRiskObjects">Whether at least one risk object exists.</param>
    /// <returns>All four checks, in a fixed order, each with whether its finding holds.</returns>
    public static IReadOnlyList<IntakeCheck> Evaluate(
        Policy? policy, DateTimeOffset lossDate, bool hasActiveClaimant, bool hasRiskObjects) =>
    [
        new(ValidationIssueCodes.NoClaimant, ValidationSeverity.Critical, ValidationIssueMessages.NoClaimant, !hasActiveClaimant),
        new(ValidationIssueCodes.NoPolicyLinked, ValidationSeverity.Warning, ValidationIssueMessages.NoPolicyLinked, policy is null),
        new(
            ValidationIssueCodes.LossDateOutsidePolicyPeriod,
            ValidationSeverity.Warning,
            ValidationIssueMessages.LossDateOutsidePolicyPeriod,
            policy is not null && !policy.Covers(lossDate)),
        new(ValidationIssueCodes.NoRiskObjects, ValidationSeverity.Warning, ValidationIssueMessages.NoRiskObjects, !hasRiskObjects),
    ];
}
