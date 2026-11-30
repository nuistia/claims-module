using ClaimsModule.Application.Messaging;

namespace ClaimsModule.Application.Reserves.AdjustReserve;

/// <summary>
/// The assessment's <c>PUT /api/claims/{id}/reserves/{reserveId}</c>: adds an Adjust transaction to the component.
/// Reserves are never updated in place (spec 6.6; decisions.md B3).
/// </summary>
/// <param name="ClaimId">The claim.</param>
/// <param name="ReserveComponentId">The component to adjust.</param>
/// <param name="Amount">The change; negative lowers the reserve (decisions.md B5).</param>
/// <param name="ChangeReason">Why the reserve changes.</param>
public sealed record AdjustReserveCommand(Guid ClaimId, Guid ReserveComponentId, decimal? Amount, string? ChangeReason)
    : ICommand<ReserveSubmissionDto>;
