using ClaimsModule.Application.Claims.CreateClaim;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Claims.Enums;

namespace ClaimsModule.Application.Claims.CheckIntake;

/// <summary>
/// A dry run of the FNOL intake checks (spec 5.4) on form data, before Create Claim: returns the validation issues
/// the new claim would get, and saves nothing (decisions.md F2). The body has the same shape as
/// <see cref="CreateClaimCommand"/>, so the form sends the same data; fields the checks don't need are ignored.
/// </summary>
public sealed record CheckClaimIntakeQuery : IQuery<IReadOnlyList<IntakeIssueDto>>
{
    /// <summary>The policy to link, or null for "Unknown Policy" intake.</summary>
    public Guid? PolicyId { get; init; }

    public DateTimeOffset? LossDate { get; init; }

    public IReadOnlyList<NewClaimParty> Parties { get; init; } = [];

    public IReadOnlyList<NewRiskObject> RiskObjects { get; init; } = [];
}

/// <summary>A validation issue the claim would get at intake.</summary>
public sealed record IntakeIssueDto(string Code, ValidationSeverity Severity, string Message);
