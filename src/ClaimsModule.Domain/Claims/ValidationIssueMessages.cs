namespace ClaimsModule.Domain.Claims;

/// <summary>The messages stored with each validation issue code, worded as in spec 8 and 5.4.</summary>
public static class ValidationIssueMessages
{
    public const string NoClaimant = "At least one Claimant party is required to open a claim.";

    public const string NoPolicyLinked = "No policy linked. Policy must be associated before reserves can be set.";

    public const string LossDateOutsidePolicyPeriod = "Loss date is outside the policy effective period.";

    public const string NoRiskObjects = "No risk objects linked to the claim.";
}
