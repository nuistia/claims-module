namespace ClaimsModule.Application.Reserves;

/// <summary>Stable codes of the reserve field rules (spec 8) that the domain's <c>ReserveErrors</c> doesn't already have.</summary>
internal static class ReserveErrorCodes
{
    public const string ComponentInvalid = "Reserve.Component.Invalid";
    public const string TransactionTypeInvalid = "Reserve.TransactionType.Invalid";
    public const string AmountRequired = "Reserve.Amount.Required";
    public const string AmountInvalid = "Reserve.Amount.Invalid";
    public const string AmountNotAllowedForReversal = "Reserve.Amount.NotAllowedForReversal";
}
