using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.ReferenceData.Enums;
using ClaimsModule.Domain.Users.Enums;

namespace ClaimsModule.Persistence.Seeding;

/// <summary>
/// Reference data seeded through <c>HasData</c> in the initial migration (spec 15.4; ARCHITECTURE.md, section 3).
/// Ids are fixed so migrations stay reproducible; application logic never hard-codes them (spec 15.4).
/// </summary>
internal static class SeedData
{
    /// <summary>The single seeded organisation (spec 15.1: "a single fixed OrganisationId GUID").</summary>
    public static readonly Guid OrganizationEntityId = Guid.Parse("0f5d6c4e-8a3b-4f21-9c7e-2b1a0d9e7f10");

    /// <summary>The CreatedAt and UpdatedAt of every seeded row.</summary>
    public static readonly DateTimeOffset SeededAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Spec 5.5, all five rows. Only POL-2023-000099 is called expired; the others are Active.</summary>
    public static readonly IReadOnlyList<PolicySeed> Policies =
    [
        new(SeedId(1, 1), "POL-2024-001001", "Meridian Transport LLC", new DateOnly(2024, 1, 1), new DateOnly(2026, 12, 31), PolicyStatus.Active, ["Vehicle", "Cargo"]),
        new(SeedId(1, 2), "POL-2024-001002", "Harborview Properties Inc", new DateOnly(2024, 6, 1), new DateOnly(2026, 5, 31), PolicyStatus.Active, ["Property", "Liability"]),
        new(SeedId(1, 3), "POL-2025-002001", "Coastal Builders Group", new DateOnly(2025, 3, 1), new DateOnly(2027, 2, 28), PolicyStatus.Active, ["Property", "Equipment"]),
        new(SeedId(1, 4), "POL-2025-002002", "Stanton Medical Group", new DateOnly(2025, 1, 1), new DateOnly(2026, 12, 31), PolicyStatus.Active, ["Liability", "Vehicle"]),
        new(SeedId(1, 5), "POL-2023-000099", "Archived Corp", new DateOnly(2020, 1, 1), new DateOnly(2021, 12, 31), PolicyStatus.Expired, ["Property"]),
    ];

    /// <summary>Spec 5.6, all ten codes, active, sorted in the spec's order. "Notes" is stored as Description.</summary>
    public static readonly IReadOnlyList<CauseOfLossCodeSeed> CauseOfLossCodes =
    [
        new(SeedId(2, 1), "COL-FIRE", "Fire", PerilCategory.Property, "Structure or contents fire", 1),
        new(SeedId(2, 2), "COL-FLOOD", "Flood", PerilCategory.Weather, "Water intrusion from external source", 2),
        new(SeedId(2, 3), "COL-THEFT", "Theft", PerilCategory.Crime, "Burglary, robbery, larceny", 3),
        new(SeedId(2, 4), "COL-VEH-COL", "Vehicle Collision", PerilCategory.Auto, "Impact with another vehicle or object", 4),
        new(SeedId(2, 5), "COL-VEH-COMP", "Vehicle Comprehensive", PerilCategory.Auto, "Weather, theft, vandalism", 5),
        new(SeedId(2, 6), "COL-LIAB", "Third Party Liability", PerilCategory.Liability, "Bodily injury or property damage to third party", 6),
        new(SeedId(2, 7), "COL-EQUIP", "Equipment Breakdown", PerilCategory.Equipment, "Mechanical or electrical failure", 7),
        new(SeedId(2, 8), "COL-WIND", "Wind / Storm", PerilCategory.Weather, "Wind, hail, hurricane", 8),
        new(SeedId(2, 9), "COL-INJURY", "Bodily Injury", PerilCategory.Liability, "Personal injury to claimant", 9),
        new(SeedId(2, 10), "COL-OTHER", "Other / Unknown", PerilCategory.General, "Catch-all for uncategorised losses", 10),
    ];

    /// <summary>The three mock users for the role switcher and test logins (ARCHITECTURE.md, sections 3 and 4.8).</summary>
    public static readonly IReadOnlyList<AppUserSeed> Users =
    [
        new(SeedId(3, 1), "handler", "Claims Handler", "handler@claimsmodule.test", UserRole.Handler),
        new(SeedId(3, 2), "supervisor", "Claims Supervisor", "supervisor@claimsmodule.test", UserRole.Supervisor),
        new(SeedId(3, 3), "manager", "Claims Manager", "manager@claimsmodule.test", UserRole.Manager),
    ];

    /// <summary>The status transition table, generated from the one list in Domain (decisions.md A9).</summary>
    public static readonly IReadOnlyList<ClaimStatusTransitionSeed> ClaimStatusTransitions =
        ClaimStatusTransitionRules.All
            .Select((rule, index) => new ClaimStatusTransitionSeed(SeedId(4, index + 1), rule.From, rule.To, rule.RequiredRole))
            .ToList();

    /// <summary>
    /// A readable fixed id per seeded row: the table number in the 4th group and the row number in the last,
    /// for example <c>00000000-0000-0000-0002-000000000001</c> for the first cause of loss code.
    /// </summary>
    private static Guid SeedId(int table, int row) => new($"00000000-0000-0000-{table:D4}-{row:D12}");
}

internal sealed record PolicySeed(
    Guid Id,
    string PolicyNumber,
    string ClientName,
    DateOnly EffectiveDate,
    DateOnly ExpirationDate,
    PolicyStatus Status,
    string[] CoverageTypes);

internal sealed record CauseOfLossCodeSeed(
    Guid Id, string Code, string Name, PerilCategory PerilCategory, string Description, int SortOrder);

internal sealed record AppUserSeed(Guid Id, string UserName, string DisplayName, string Email, UserRole Role);

internal sealed record ClaimStatusTransitionSeed(Guid Id, ClaimStatus FromStatus, ClaimStatus ToStatus, UserRole RequiredRole);
