using ClaimsModule.Application.Messaging;

namespace ClaimsModule.Application.Policies.GetPolicyCoverage;

/// <summary>
/// One policy's period and coverage types, shown after the policy is picked (spec 5.2 step 1). Coverage is
/// reference data only; it is not evaluated (spec 2, out of scope).
/// </summary>
public sealed record GetPolicyCoverageQuery(Guid PolicyId) : IQuery<PolicyDto>;
