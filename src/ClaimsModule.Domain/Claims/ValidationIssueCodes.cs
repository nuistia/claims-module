namespace ClaimsModule.Domain.Claims;

/// <summary>
/// Codes of the validation issues stored on a claim. Only state-level findings are stored;
/// field-level errors (future loss date, short description, unknown code) reject the request with 422 instead.
/// </summary>
public static class ValidationIssueCodes
{
    /// <summary>BR-C-03 / BR-P-01. Critical.</summary>
    public const string NoClaimant = "NO_CLAIMANT";

    /// <summary>BR-C-06. Warning.</summary>
    public const string NoPolicyLinked = "NO_POLICY_LINKED";

    /// <summary>BR-C-02. Warning.</summary>
    public const string LossDateOutsidePolicyPeriod = "LOSS_DATE_OUTSIDE_POLICY_PERIOD";

    /// <summary>Spec 5.4. Warning.</summary>
    public const string NoRiskObjects = "NO_RISK_OBJECTS";
}
