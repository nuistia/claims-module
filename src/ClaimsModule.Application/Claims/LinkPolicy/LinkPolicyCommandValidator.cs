using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Claims.CreateClaim;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Application.Claims.LinkPolicy;

internal sealed class LinkPolicyCommandValidator : AbstractValidator<LinkPolicyCommand>
{
    public LinkPolicyCommandValidator(IReadDbContext readDb)
    {
        // Same rule and code as at intake: an unknown policy is a bad input (422), not a missing claim (404).
        RuleFor(c => c.PolicyId)
            .MustAsync((policyId, ct) => readDb.Policies.AnyAsync(p => p.Id == policyId, ct))
            .WithErrorCode(ClaimErrorCodes.PolicyNotFound)
            .WithMessage("Policy not found.");
    }
}
