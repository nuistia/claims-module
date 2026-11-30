using ClaimsModule.Domain.ReferenceData.Enums;

namespace ClaimsModule.Application.Policies;

/// <summary>A simulated policy with its period and coverage types (spec 6, 10.3).</summary>
public sealed class PolicyDto
{
    public Guid Id { get; init; }

    public string PolicyNumber { get; init; } = null!;

    public string ClientName { get; init; } = null!;

    public DateOnly EffectiveDate { get; init; }

    public DateOnly ExpirationDate { get; init; }

    public PolicyStatus Status { get; init; }

    public IReadOnlyList<string> CoverageTypes { get; init; } = [];
}
