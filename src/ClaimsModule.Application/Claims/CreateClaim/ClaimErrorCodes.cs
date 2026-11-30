namespace ClaimsModule.Application.Claims.CreateClaim;

/// <summary>Stable codes of the FNOL field rules (spec 8), so tests and the frontend can rely on them.</summary>
internal static class ClaimErrorCodes
{
    public const string LossDateRequired = "Claim.LossDate.Required";
    public const string LossDateInFuture = "Claim.LossDate.InFuture";
    public const string LossDescriptionTooShort = "Claim.LossDescription.TooShort";
    public const string CauseOfLossCodeInvalid = "Claim.CauseOfLossCode.Invalid";
    public const string PolicyNotFound = "Claim.Policy.NotFound";
    public const string EstimatedLossInvalid = "Claim.EstimatedLoss.Invalid";
    public const string TooLong = "Claim.Field.TooLong";
    public const string InvalidValue = "Claim.Field.Invalid";
    public const string PartyNameRequired = "Claim.Party.NameRequired";
    public const string PartyEmailInvalid = "Claim.Party.EmailInvalid";
    public const string RiskObjectDescriptionRequired = "Claim.RiskObject.DescriptionRequired";
    public const string MoreThanOnePrimaryRiskObject = "Claim.RiskObject.MoreThanOnePrimary";
}
