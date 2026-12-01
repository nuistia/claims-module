using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Claims.CreateClaim;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Application.Claims.CheckIntake;

/// <summary>
/// Only what the intake checks need: a loss date and, when given, an existing policy. The other field rules are
/// checked by Create Claim itself, which the form calls next.
/// </summary>
internal sealed class CheckClaimIntakeQueryValidator : AbstractValidator<CheckClaimIntakeQuery>
{
    public CheckClaimIntakeQueryValidator(IReadDbContext readDb)
    {
        RuleFor(q => q.LossDate)
            .NotNull().WithErrorCode(ClaimErrorCodes.LossDateRequired).WithMessage("Loss date is required.");

        RuleFor(q => q.PolicyId)
            .MustAsync(async (policyId, ct) => await readDb.Policies.AnyAsync(p => p.Id == policyId, ct))
            .When(q => q.PolicyId.HasValue)
            .WithErrorCode(ClaimErrorCodes.PolicyNotFound)
            .WithMessage("Policy not found.");

        RuleForEach(q => q.Parties).ChildRules(party =>
            party.RuleFor(p => p.Role).IsInEnum().WithErrorCode(ClaimErrorCodes.InvalidValue));
    }
}
