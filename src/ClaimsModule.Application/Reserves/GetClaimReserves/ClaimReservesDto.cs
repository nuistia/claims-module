using ClaimsModule.Application.Claims.GetClaimDetail;

namespace ClaimsModule.Application.Reserves.GetClaimReserves;

/// <summary>
/// The Reserves tab (spec 10.2, 11.3): the balance and pending amount per component, and the full history, newest first.
/// </summary>
public sealed class ClaimReservesDto
{
    /// <summary>Indemnity + Expense + ALAE balances, as on the dashboard (decisions.md A23).</summary>
    public decimal TotalReserves { get; init; }

    public bool ReserveLimitOverride { get; init; }

    public IReadOnlyList<ReserveComponentSummaryDto> Components { get; init; } = [];

    public IReadOnlyList<ReserveTransactionDto> Transactions { get; init; } = [];
}
