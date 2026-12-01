using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.ReferenceData;
using ClaimsModule.Domain.ReferenceData.Enums;

namespace ClaimsModule.Domain.Tests;

/// <summary>Shared test data. Policies mirror the spec's seed data (spec 5.5).</summary>
internal static class TestData
{
    /// <summary>A fixed "now" in UTC, so tests never depend on the real clock.</summary>
    public static readonly DateTimeOffset Now = new(2026, 6, 15, 10, 0, 0, TimeSpan.Zero);

    /// <summary>At least 20 characters (BR-C-07).</summary>
    public const string ValidLossDescription = "Kitchen fire spread to the living room overnight.";

    public const string FireCode = "COL-FIRE";

    public static readonly Guid HandlerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    public static readonly Guid SupervisorId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    public static readonly Guid ManagerId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    public static ClaimNumber ClaimNumber142 => ClaimNumber.Create(2026, 142);

    /// <summary>
    /// The spec's minimum seed policies (spec 5.5), all five rows. The spec gives no status column;
    /// only POL-2023-000099 is called expired, so the other four are Active.
    /// </summary>
    public static readonly IReadOnlyList<SpecPolicyRow> SpecPolicies =
    [
        new("POL-2024-001001", "Meridian Transport LLC", new DateOnly(2024, 1, 1), new DateOnly(2026, 12, 31), PolicyStatus.Active, ["Vehicle", "Cargo"]),
        new("POL-2024-001002", "Harborview Properties Inc", new DateOnly(2024, 6, 1), new DateOnly(2026, 5, 31), PolicyStatus.Active, ["Property", "Liability"]),
        new("POL-2025-002001", "Coastal Builders Group", new DateOnly(2025, 3, 1), new DateOnly(2027, 2, 28), PolicyStatus.Active, ["Property", "Equipment"]),
        new("POL-2025-002002", "Stanton Medical Group", new DateOnly(2025, 1, 1), new DateOnly(2026, 12, 31), PolicyStatus.Active, ["Liability", "Vehicle"]),
        new("POL-2023-000099", "Archived Corp", new DateOnly(2020, 1, 1), new DateOnly(2021, 12, 31), PolicyStatus.Expired, ["Property"]),
    ];

    /// <summary>Policy numbers of <see cref="SpecPolicies"/>, as theory data.</summary>
    public static TheoryData<string> SpecPolicyNumbers
    {
        get
        {
            var data = new TheoryData<string>();
            foreach (var row in SpecPolicies)
            {
                data.Add(row.PolicyNumber);
            }

            return data;
        }
    }

    public static SpecPolicyRow SpecRow(string policyNumber) => SpecPolicies.Single(row => row.PolicyNumber == policyNumber);

    public static Policy SpecPolicy(string policyNumber)
    {
        var row = SpecRow(policyNumber);
        return Policy.Create(Guid.NewGuid(), row.PolicyNumber, row.ClientName, row.EffectiveDate, row.ExpirationDate, row.Status, row.CoverageTypes);
    }

    /// <summary>POL-2024-001001, Meridian Transport LLC, 2024-01-01 to 2026-12-31.</summary>
    public static Policy MeridianPolicy() => SpecPolicy("POL-2024-001001");

    /// <summary>POL-2024-001002, Harborview Properties Inc, 2024-06-01 to 2026-05-31 (ends before <see cref="Now"/>).</summary>
    public static Policy HarborviewPolicy() => SpecPolicy("POL-2024-001002");

    /// <summary>POL-2023-000099, Archived Corp, 2020-01-01 to 2021-12-31 (the expired one).</summary>
    public static Policy ArchivedPolicy() => SpecPolicy("POL-2023-000099");

    public static Claim NewClaim(Policy? policy = null, Money? estimatedLoss = null) => Claim.Create(
        ClaimNumber142,
        policy,
        ClaimSeverity.Standard,
        Now,
        Now.AddDays(-2),
        ValidLossDescription,
        "12 Harbor Road",
        FireCode,
        estimatedLoss,
        policeReportNumber: null);

    public static ClaimParty AddPerson(Claim claim, PartyRole role, string firstName = "Jane", string lastName = "Doe") =>
        claim.AddParty(role, PartyType.Person, firstName, lastName, null, ContactInfo.None, null, Now).Value;
}

/// <summary>One row of the spec's seed policy table (spec 5.5).</summary>
internal sealed record SpecPolicyRow(
    string PolicyNumber,
    string ClientName,
    DateOnly EffectiveDate,
    DateOnly ExpirationDate,
    PolicyStatus Status,
    string[] CoverageTypes);
