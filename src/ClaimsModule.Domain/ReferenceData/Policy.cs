using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.ReferenceData.Enums;

namespace ClaimsModule.Domain.ReferenceData;

/// <summary>
/// A simulated insurance policy (spec 5.5, 9.10). Seeded reference data, read-only in this module.
/// </summary>
public sealed class Policy : Entity
{
    private Policy()
    {
        // For EF Core.
    }

    private Policy(
        Guid id,
        string policyNumber,
        string clientName,
        DateOnly effectiveDate,
        DateOnly expirationDate,
        PolicyStatus status,
        IReadOnlyList<string> coverageTypes)
        : base(id)
    {
        PolicyNumber = policyNumber;
        ClientName = clientName;
        EffectiveDate = effectiveDate;
        ExpirationDate = expirationDate;
        Status = status;
        CoverageTypes = coverageTypes;
    }

    public string PolicyNumber { get; private set; } = null!;

    public string ClientName { get; private set; } = null!;

    public DateOnly EffectiveDate { get; private set; }

    public DateOnly ExpirationDate { get; private set; }

    public PolicyStatus Status { get; private set; }

    /// <summary>Coverage type names, for example "Vehicle" and "Cargo". Stored as a JSON array.</summary>
    public IReadOnlyList<string> CoverageTypes { get; private set; } = [];

    /// <summary>Creates a policy with a known id, for reference data seeding.</summary>
    public static Policy Create(
        Guid id,
        string policyNumber,
        string clientName,
        DateOnly effectiveDate,
        DateOnly expirationDate,
        PolicyStatus status,
        IReadOnlyList<string> coverageTypes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(policyNumber);
        ArgumentException.ThrowIfNullOrWhiteSpace(clientName);
        ArgumentNullException.ThrowIfNull(coverageTypes);
        if (expirationDate < effectiveDate)
        {
            throw new ArgumentException("A policy cannot expire before it takes effect.", nameof(expirationDate));
        }

        return new Policy(id, policyNumber, clientName, effectiveDate, expirationDate, status, coverageTypes);
    }

    /// <summary>
    /// Whether the loss date falls inside the policy period (BR-C-02). Both ends are inclusive,
    /// and the comparison uses the loss's calendar date in UTC.
    /// </summary>
    public bool Covers(DateTimeOffset lossDate)
    {
        var lossDay = DateOnly.FromDateTime(lossDate.UtcDateTime);
        return lossDay >= EffectiveDate && lossDay <= ExpirationDate;
    }
}
