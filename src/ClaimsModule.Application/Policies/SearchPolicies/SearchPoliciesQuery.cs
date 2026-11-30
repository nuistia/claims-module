using ClaimsModule.Application.Messaging;

namespace ClaimsModule.Application.Policies.SearchPolicies;

/// <summary>
/// Policy lookup for FNOL step 1 (spec 5.2, 10.3): part of a policy number or client name. An empty term lists
/// the first policies, so the picker has something to show before the user types.
/// </summary>
public sealed record SearchPoliciesQuery(string? Q) : IQuery<IReadOnlyList<PolicyDto>>;
