using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Enums;

namespace ClaimsModule.Domain.Tests.Claims;

public class IntakeChecksTests
{
    private static readonly DateTimeOffset LossDateInMeridianPeriod = new(2025, 6, 15, 10, 30, 0, TimeSpan.Zero);

    #region Evaluate tests

    // Spec 5.4: every check is returned, in a fixed order, with its severity.
    [Fact]
    public void Evaluate_ReturnsAllFourChecksWithTheirSeverities()
    {
        var checks = IntakeChecks.Evaluate(TestData.MeridianPolicy(), LossDateInMeridianPeriod, hasActiveClaimant: true, hasRiskObjects: true);

        Assert.Equal(
            [
                (ValidationIssueCodes.NoClaimant, ValidationSeverity.Critical),
                (ValidationIssueCodes.NoPolicyLinked, ValidationSeverity.Warning),
                (ValidationIssueCodes.LossDateOutsidePolicyPeriod, ValidationSeverity.Warning),
                (ValidationIssueCodes.NoRiskObjects, ValidationSeverity.Warning),
            ],
            checks.Select(c => (c.Code, c.Severity)));
    }

    // A complete intake raises nothing.
    [Fact]
    public void Evaluate_CompleteIntake_NoFindingHolds()
    {
        var checks = IntakeChecks.Evaluate(TestData.MeridianPolicy(), LossDateInMeridianPeriod, hasActiveClaimant: true, hasRiskObjects: true);

        Assert.DoesNotContain(checks, c => c.Holds);
    }

    // BR-C-03, BR-C-06, spec 5.4: nothing at all gives the Critical no-claimant finding and the two Warnings.
    [Fact]
    public void Evaluate_NoPolicyNoClaimantNoRiskObjects_HoldsForThreeFindings()
    {
        var checks = IntakeChecks.Evaluate(policy: null, LossDateInMeridianPeriod, hasActiveClaimant: false, hasRiskObjects: false);

        Assert.Equal(
            [ValidationIssueCodes.NoClaimant, ValidationIssueCodes.NoPolicyLinked, ValidationIssueCodes.NoRiskObjects],
            checks.Where(c => c.Holds).Select(c => c.Code));
    }

    // BR-C-02 with boundary values: the Meridian policy runs 2024-01-01 to 2026-12-31, both days included.
    [Theory]
    [InlineData("2023-12-31T23:59:59+00:00", true)]
    [InlineData("2024-01-01T00:00:00+00:00", false)]
    [InlineData("2026-12-31T23:59:59+00:00", false)]
    [InlineData("2027-01-01T00:00:00+00:00", true)]
    public void Evaluate_LossDateAroundPolicyPeriod_OutsidePeriodHoldsOnlyOutside(string lossDate, bool expectedOutside)
    {
        var checks = IntakeChecks.Evaluate(TestData.MeridianPolicy(), DateTimeOffset.Parse(lossDate, System.Globalization.CultureInfo.InvariantCulture), hasActiveClaimant: true, hasRiskObjects: true);

        Assert.Equal(expectedOutside, checks.Single(c => c.Code == ValidationIssueCodes.LossDateOutsidePolicyPeriod).Holds);
    }

    // Without a policy the period can't be checked: only "no policy linked" holds.
    [Fact]
    public void Evaluate_NoPolicy_OutsidePeriodDoesNotHold()
    {
        var checks = IntakeChecks.Evaluate(policy: null, LossDateInMeridianPeriod, hasActiveClaimant: true, hasRiskObjects: true);

        Assert.Equal([ValidationIssueCodes.NoPolicyLinked], checks.Where(c => c.Holds).Select(c => c.Code));
    }

    #endregion
}
