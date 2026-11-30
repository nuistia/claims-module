using ClaimsModule.Application.Messaging;

namespace ClaimsModule.Application.Claims.Sla;

/// <summary>
/// Writes an <c>SLA_BREACH_DETECTED</c> entry for each of the given claims of the current organisation that is in
/// breach and has had no such entry in the last 24 hours (spec 12.2). The claim itself is not changed (decisions.md B2).
/// Sent by the SLA monitoring job, once per organisation.
/// </summary>
/// <param name="ClaimIds">Candidates found by the job's scan; each is checked again here.</param>
/// <returns>The number of entries written.</returns>
public sealed record RecordSlaBreachesCommand(IReadOnlyCollection<Guid> ClaimIds) : ICommand<int>;
