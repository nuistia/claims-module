namespace ClaimsModule.Domain.Claims;

/// <summary>
/// What a status change needs to know about the claim's reserves. Reserves are a separate aggregate
/// (<see cref="Reserves.ReserveComponent"/>), so the command handler reads these facts and passes them in.
/// </summary>
/// <remarks>
/// Reading them outside the Claim aggregate is safe: every reserve change also changes the claim's row version
/// (<see cref="Claim.RecordReserveChange"/>, decisions.md T1), so a reserve change that lands between this read
/// and the save makes the status change fail with a concurrency conflict (409).
/// </remarks>
/// <param name="HasPendingTransactions">A reserve transaction is waiting for approval (closure condition CC-01).</param>
/// <param name="HasApprovedTransaction">A reserve transaction is approved or auto-approved (needed for PendingPayment).</param>
/// <param name="HasOpenBalance">A reserve component has a current amount above zero (closure condition CC-04).</param>
public sealed record ClaimReserveSummary(bool HasPendingTransactions, bool HasApprovedTransaction, bool HasOpenBalance)
{
    /// <summary>A claim with no reserves.</summary>
    public static readonly ClaimReserveSummary None = new(false, false, false);
}
