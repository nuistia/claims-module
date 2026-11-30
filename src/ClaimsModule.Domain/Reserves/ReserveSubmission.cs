namespace ClaimsModule.Domain.Reserves;

/// <summary>The outcome of a successful reserve submission: the new transaction and any warning to show.</summary>
/// <param name="Transaction">The new transaction, auto-approved or pending approval.</param>
/// <param name="ExceedsClaimLimit">
/// The transaction would take the claim's total above $10M and the claim has no override, so it waits for a Manager
/// and can't be approved until the override is set (BR-R-05, decisions.md B18).
/// </param>
public sealed record ReserveSubmission(ReserveTransaction Transaction, bool ExceedsClaimLimit)
{
    /// <summary>The spec's warning text (spec 8, aggregate check).</summary>
    public const string ClaimLimitWarning = "Total reserves will exceed $10,000,000. Manager override required.";
}
