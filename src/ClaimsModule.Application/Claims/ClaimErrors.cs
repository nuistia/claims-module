using ClaimsModule.Domain.Common.Results;

namespace ClaimsModule.Application.Claims;

internal static class ClaimErrors
{
    public static Error NotFound(Guid claimId) =>
        Error.NotFound("Claim.NotFound", $"Claim '{claimId}' was not found.");
}
