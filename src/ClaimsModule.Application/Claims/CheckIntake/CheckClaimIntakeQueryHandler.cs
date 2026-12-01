using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Common.Results;
using ClaimsModule.Domain.ReferenceData;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Application.Claims.CheckIntake;

/// <summary>
/// Runs the same domain checks as Create Claim (<see cref="IntakeChecks"/>) on the form data and returns the findings
/// that hold. Reads the policy only; nothing is created or saved.
/// </summary>
internal sealed class CheckClaimIntakeQueryHandler : IQueryHandler<CheckClaimIntakeQuery, IReadOnlyList<IntakeIssueDto>>
{
    private readonly IReadDbContext _readDb;

    public CheckClaimIntakeQueryHandler(IReadDbContext readDb)
    {
        _readDb = readDb;
    }

    public async Task<Result<IReadOnlyList<IntakeIssueDto>>> Handle(CheckClaimIntakeQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        Policy? policy = request.PolicyId is { } policyId
            ? await _readDb.Policies.FirstOrDefaultAsync(p => p.Id == policyId, cancellationToken)
            : null;

        // Every party at intake is active, so "has an active claimant" is "has a Claimant".
        var checks = IntakeChecks.Evaluate(
            policy,
            request.LossDate!.Value,
            hasActiveClaimant: request.Parties.Any(p => p.Role == PartyRole.Claimant),
            hasRiskObjects: request.RiskObjects.Count > 0);

        return checks
            .Where(c => c.Holds)
            .Select(c => new IntakeIssueDto(c.Code, c.Severity, c.Message))
            .ToList();
    }
}
