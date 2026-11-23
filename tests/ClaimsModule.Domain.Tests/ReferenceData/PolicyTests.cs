using ClaimsModule.Domain.ReferenceData;
using ClaimsModule.Domain.ReferenceData.Enums;

namespace ClaimsModule.Domain.Tests.ReferenceData;

public class PolicyTests
{
    #region Create tests

    // Spec 5.5 minimum seed data / 9.10: every seed policy keeps number, client, period, status and
    // coverage types (decision D6: a list).
    [Theory]
    [MemberData(nameof(TestData.SpecPolicyNumbers), MemberType = typeof(TestData))]
    public void Create_SpecSeedPolicy_StoresSeedFields(string policyNumber)
    {
        var row = TestData.SpecRow(policyNumber);

        var policy = TestData.SpecPolicy(policyNumber);

        Assert.Equal(row.PolicyNumber, policy.PolicyNumber);
        Assert.Equal(row.ClientName, policy.ClientName);
        Assert.Equal(row.EffectiveDate, policy.EffectiveDate);
        Assert.Equal(row.ExpirationDate, policy.ExpirationDate);
        Assert.Equal(row.Status, policy.Status);
        Assert.Equal(row.CoverageTypes, policy.CoverageTypes);
    }

    // Spec 5.5: the minimum set is five policies with unique numbers, one of them expired.
    [Fact]
    public void SpecSeedData_HasFiveUniquePoliciesAndOneExpired()
    {
        Assert.Equal(5, TestData.SpecPolicies.Count);
        Assert.Equal(5, TestData.SpecPolicies.Select(row => row.PolicyNumber).Distinct().Count());
        Assert.Equal("POL-2023-000099", Assert.Single(TestData.SpecPolicies, row => row.Status == PolicyStatus.Expired).PolicyNumber);
    }

    // A one-day policy is valid (boundary: expiration equals effective date).
    [Fact]
    public void Create_ExpirationEqualsEffective_IsAllowed()
    {
        var day = new DateOnly(2025, 3, 1);

        var policy = Policy.Create(Guid.NewGuid(), "POL-X", "Client", day, day, PolicyStatus.Active, []);

        Assert.Equal(policy.EffectiveDate, policy.ExpirationDate);
    }

    // A policy can't expire before it takes effect (boundary: one day before).
    [Fact]
    public void Create_ExpirationBeforeEffective_Throws()
    {
        Assert.Throws<ArgumentException>(() => Policy.Create(
            Guid.NewGuid(), "POL-X", "Client", new DateOnly(2025, 3, 2), new DateOnly(2025, 3, 1), PolicyStatus.Active, []));
    }

    [Theory]
    [InlineData("", "Client")]
    [InlineData("POL-X", " ")]
    public void Create_BlankNumberOrClient_Throws(string number, string client)
    {
        Assert.ThrowsAny<ArgumentException>(() => Policy.Create(
            Guid.NewGuid(), number, client, new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31), PolicyStatus.Active, []));
    }

    #endregion

    #region Covers tests

    // BR-C-02 on every spec seed policy: the first and last day are covered (inclusive, our reading),
    // at the first and last second of the day.
    [Theory]
    [MemberData(nameof(TestData.SpecPolicyNumbers), MemberType = typeof(TestData))]
    public void Covers_SpecSeedPolicy_FirstAndLastDay_ReturnsTrue(string policyNumber)
    {
        var row = TestData.SpecRow(policyNumber);
        var policy = TestData.SpecPolicy(policyNumber);

        Assert.True(policy.Covers(StartOfDayUtc(row.EffectiveDate)));
        Assert.True(policy.Covers(EndOfDayUtc(row.EffectiveDate)));
        Assert.True(policy.Covers(StartOfDayUtc(row.ExpirationDate)));
        Assert.True(policy.Covers(EndOfDayUtc(row.ExpirationDate)));
    }

    // BR-C-02 on every spec seed policy: a date in the middle of the period is covered.
    [Theory]
    [MemberData(nameof(TestData.SpecPolicyNumbers), MemberType = typeof(TestData))]
    public void Covers_SpecSeedPolicy_MidPeriod_ReturnsTrue(string policyNumber)
    {
        var row = TestData.SpecRow(policyNumber);
        var days = row.ExpirationDate.DayNumber - row.EffectiveDate.DayNumber;
        var middle = row.EffectiveDate.AddDays(days / 2);

        Assert.True(TestData.SpecPolicy(policyNumber).Covers(StartOfDayUtc(middle).AddHours(12)));
    }

    // BR-C-02 on every spec seed policy: one second before the period and one second after it are
    // outside, which raises the Warning.
    [Theory]
    [MemberData(nameof(TestData.SpecPolicyNumbers), MemberType = typeof(TestData))]
    public void Covers_SpecSeedPolicy_DayBeforeAndDayAfter_ReturnsFalse(string policyNumber)
    {
        var row = TestData.SpecRow(policyNumber);
        var policy = TestData.SpecPolicy(policyNumber);

        Assert.False(policy.Covers(StartOfDayUtc(row.EffectiveDate).AddSeconds(-1)));
        Assert.False(policy.Covers(EndOfDayUtc(row.ExpirationDate).AddSeconds(1)));
    }

    // BR-C-02: Harborview (POL-2024-001002) ended on 2026-05-31, so a loss on 2026-06-13 is outside
    // its period even though the seed data doesn't mark it expired.
    [Fact]
    public void Covers_HarborviewPolicyWithRecentLoss_ReturnsFalse()
    {
        Assert.False(TestData.HarborviewPolicy().Covers(TestData.Now.AddDays(-2)));
    }

    // BR-C-02: the loss date must fall within the effective and expiration dates (both inclusive, our reading).
    // Meridian policy runs 2024-01-01 to 2026-12-31. Boundaries on both ends plus random dates inside.
    [Theory]
    [InlineData("2024-01-01T00:00:00Z")]
    [InlineData("2024-01-01T23:59:59Z")]
    [InlineData("2025-07-14T09:30:00Z")]
    [InlineData("2026-06-13T10:00:00Z")]
    [InlineData("2026-12-31T00:00:00Z")]
    [InlineData("2026-12-31T23:59:59Z")]
    public void Covers_LossDateInsidePolicyPeriod_ReturnsTrue(string lossDate)
    {
        Assert.True(TestData.MeridianPolicy().Covers(DateTimeOffset.Parse(lossDate, System.Globalization.CultureInfo.InvariantCulture)));
    }

    // BR-C-02: outside the period gives the Warning "Loss date is outside the policy effective period."
    // Boundaries one second before and after the period plus random dates outside.
    [Theory]
    [InlineData("2023-12-31T23:59:59Z")]
    [InlineData("2027-01-01T00:00:00Z")]
    [InlineData("2019-05-20T12:00:00Z")]
    [InlineData("2030-01-01T00:00:00Z")]
    public void Covers_LossDateOutsidePolicyPeriod_ReturnsFalse(string lossDate)
    {
        Assert.False(TestData.MeridianPolicy().Covers(DateTimeOffset.Parse(lossDate, System.Globalization.CultureInfo.InvariantCulture)));
    }

    // Spec 5.5: POL-2023-000099 is expired and is used to test the "outside the policy period" Warning.
    [Fact]
    public void Covers_ExpiredSeedPolicyWithRecentLoss_ReturnsFalse()
    {
        Assert.False(TestData.ArchivedPolicy().Covers(TestData.Now.AddDays(-2)));
    }

    // Spec 15.1: timestamps are UTC, so the calendar date is taken in UTC. 2024-01-01 01:00 at UTC+2 is
    // 2023-12-31 23:00 UTC, which is before the policy starts.
    [Fact]
    public void Covers_LocalTimeJustAfterMidnight_UsesUtcDate()
    {
        var lossDate = new DateTimeOffset(2024, 1, 1, 1, 0, 0, TimeSpan.FromHours(2));

        Assert.False(TestData.MeridianPolicy().Covers(lossDate));
    }

    #endregion

    private static DateTimeOffset StartOfDayUtc(DateOnly date) => new(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

    private static DateTimeOffset EndOfDayUtc(DateOnly date) => new(date.ToDateTime(new TimeOnly(23, 59, 59)), TimeSpan.Zero);
}
