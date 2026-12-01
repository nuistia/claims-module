using ClaimsModule.Domain.Common.Results;

namespace ClaimsModule.Application.Policies;

internal static class PolicyErrors
{
    public static Error NotFound(Guid policyId) =>
        Error.NotFound("Policy.NotFound", $"Policy '{policyId}' was not found.");
}
