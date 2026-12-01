namespace ClaimsModule.Application.ReferenceData.GetReserveAuthority;

/// <summary>
/// The reserve authority limits (spec 6.3, BR-R-05), so the frontend's authority indicator shows the same thresholds
/// the API applies.
/// </summary>
/// <param name="AutoApprovalLimit">Transactions up to this absolute amount are auto-approved.</param>
/// <param name="SupervisorLimit">Up to this absolute amount a Supervisor or Manager approves; above it, a Manager.</param>
/// <param name="ClaimTotalLimit">The most a claim's reserves may total without the Manager's override.</param>
/// <param name="Currency">The currency of the limits.</param>
public sealed record ReserveAuthorityDto(
    decimal AutoApprovalLimit, decimal SupervisorLimit, decimal ClaimTotalLimit, string Currency);
