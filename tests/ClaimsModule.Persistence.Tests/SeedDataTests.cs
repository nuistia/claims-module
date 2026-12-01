using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.ReferenceData;
using ClaimsModule.Domain.Users;
using ClaimsModule.Persistence.Seeding;
using Microsoft.EntityFrameworkCore.Metadata;

namespace ClaimsModule.Persistence.Tests;

/// <summary>Checks the HasData rows against the spec's minimum seed data (spec 5.5, 5.6, 15.4).</summary>
public sealed class SeedDataTests
{
    private static readonly IModel Model = ModelFixture.DesignTimeModel();

    private static List<IDictionary<string, object?>> Rows<TEntity>() =>
        Model.FindEntityType(typeof(TEntity))!.GetSeedData().Select(row => (IDictionary<string, object?>)row).ToList();

    // Spec 5.5: all five policies, with the spec's values.
    [Theory]
    [InlineData("POL-2024-001001", "Meridian Transport LLC", "2024-01-01", "2026-12-31", "Active", "Vehicle,Cargo")]
    [InlineData("POL-2024-001002", "Harborview Properties Inc", "2024-06-01", "2026-05-31", "Active", "Property,Liability")]
    [InlineData("POL-2025-002001", "Coastal Builders Group", "2025-03-01", "2027-02-28", "Active", "Property,Equipment")]
    [InlineData("POL-2025-002002", "Stanton Medical Group", "2025-01-01", "2026-12-31", "Active", "Liability,Vehicle")]
    [InlineData("POL-2023-000099", "Archived Corp", "2020-01-01", "2021-12-31", "Expired", "Property")]
    public void Policies_ContainSpecRow(
        string policyNumber, string clientName, string effective, string expiration, string status, string coverage)
    {
        var row = Rows<Policy>().Single(r => (string)r["PolicyNumber"]! == policyNumber);

        Assert.Equal(clientName, row["ClientName"]);
        Assert.Equal(DateOnly.Parse(effective, System.Globalization.CultureInfo.InvariantCulture), row["EffectiveDate"]);
        Assert.Equal(DateOnly.Parse(expiration, System.Globalization.CultureInfo.InvariantCulture), row["ExpirationDate"]);
        Assert.Equal(status, row["Status"]!.ToString());
        Assert.Equal(coverage.Split(','), (IEnumerable<string>)row["CoverageTypes"]!);
    }

    [Fact]
    public void Policies_HaveExactlyTheFiveSpecRows() => Assert.Equal(5, Rows<Policy>().Count);

    // Spec 5.6: all ten cause of loss codes, active, in the spec's order.
    [Theory]
    [InlineData("COL-FIRE", "Fire", "Property", "Structure or contents fire", 1)]
    [InlineData("COL-FLOOD", "Flood", "Weather", "Water intrusion from external source", 2)]
    [InlineData("COL-THEFT", "Theft", "Crime", "Burglary, robbery, larceny", 3)]
    [InlineData("COL-VEH-COL", "Vehicle Collision", "Auto", "Impact with another vehicle or object", 4)]
    [InlineData("COL-VEH-COMP", "Vehicle Comprehensive", "Auto", "Weather, theft, vandalism", 5)]
    [InlineData("COL-LIAB", "Third Party Liability", "Liability", "Bodily injury or property damage to third party", 6)]
    [InlineData("COL-EQUIP", "Equipment Breakdown", "Equipment", "Mechanical or electrical failure", 7)]
    [InlineData("COL-WIND", "Wind / Storm", "Weather", "Wind, hail, hurricane", 8)]
    [InlineData("COL-INJURY", "Bodily Injury", "Liability", "Personal injury to claimant", 9)]
    [InlineData("COL-OTHER", "Other / Unknown", "General", "Catch-all for uncategorised losses", 10)]
    public void CauseOfLossCodes_ContainSpecRow(string code, string name, string peril, string notes, int sortOrder)
    {
        var row = Rows<CauseOfLossCode>().Single(r => (string)r["Code"]! == code);

        Assert.Equal(name, row["Name"]);
        Assert.Equal(peril, row["PerilCategory"]!.ToString());
        Assert.Equal(notes, row["Description"]);
        Assert.Equal(sortOrder, row["SortOrder"]);
        Assert.Equal(true, row["IsActive"]);
    }

    [Fact]
    public void CauseOfLossCodes_HaveExactlyTheTenSpecRows() => Assert.Equal(10, Rows<CauseOfLossCode>().Count);

    // Decisions.md A9: the seeded table is generated from the one list in Domain, so the two can't drift.
    [Fact]
    public void ClaimStatusTransitions_MatchTheDomainRules()
    {
        var seeded = Rows<ClaimStatusTransition>()
            .Select(r => ($"{r["FromStatus"]}", $"{r["ToStatus"]}", $"{r["RequiredRole"]}"))
            .ToList();
        var rules = ClaimStatusTransitionRules.All
            .Select(r => (r.From.ToString(), r.To.ToString(), r.RequiredRole.ToString()))
            .ToList();

        Assert.Equal(12, seeded.Count);
        Assert.Equal(rules, seeded);
    }

    // ARCHITECTURE.md, section 3: one mock user per role.
    [Fact]
    public void AppUsers_HaveOneActiveUserPerRole()
    {
        var roles = Rows<AppUser>().Where(r => (bool)r["IsActive"]!).Select(r => r["Role"]!.ToString()).Order(StringComparer.Ordinal);

        Assert.Equal(["Handler", "Manager", "Supervisor"], roles);
    }

    // Spec 15.1: one fixed organisation for every seeded row.
    [Fact]
    public void EverySeededRow_BelongsToTheSeedOrganisation()
    {
        var rows = Model.GetEntityTypes().SelectMany(e => e.GetSeedData()).ToList();

        Assert.Equal(30, rows.Count);
        Assert.All(rows, row => Assert.Equal(SeedData.OrganizationEntityId, row["OrganizationEntityId"]));
    }
}
