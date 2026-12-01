using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Enums;

namespace ClaimsModule.Domain.Tests.Claims;

public class ClaimSlaTests
{
    #region AppliesTo tests

    // Spec 12.2: only Draft and Open claims are watched.
    [Theory]
    [InlineData(ClaimStatus.Draft, true)]
    [InlineData(ClaimStatus.Open, true)]
    [InlineData(ClaimStatus.UnderInvestigation, false)]
    [InlineData(ClaimStatus.PendingPayment, false)]
    [InlineData(ClaimStatus.Closed, false)]
    [InlineData(ClaimStatus.Reopened, false)]
    [InlineData(ClaimStatus.Withdrawn, false)]
    public void AppliesTo_EachStatus_OnlyDraftAndOpen(ClaimStatus status, bool expected)
    {
        Assert.Equal(expected, ClaimSla.AppliesTo(status));
    }

    #endregion

    #region IsBreached tests

    // Spec 12.2: UpdatedAt < now − 48h. BVA around the 48-hour mark.
    [Theory]
    [InlineData(0, false)]
    [InlineData(47 * 3600, false)]
    [InlineData(48 * 3600, false)]
    [InlineData(48 * 3600 + 1, true)]
    [InlineData(30 * 24 * 3600, true)]
    public void IsBreached_OpenClaim_BreachedOnlyAfterMoreThan48Hours(int secondsSinceUpdate, bool expected)
    {
        var lastUpdatedAt = TestData.Now.AddSeconds(-secondsSinceUpdate);

        Assert.Equal(expected, ClaimSla.IsBreached(ClaimStatus.Open, lastUpdatedAt, TestData.Now));
    }

    [Fact]
    public void IsBreached_JustOver48Hours_UsesStrictComparison()
    {
        var lastUpdatedAt = TestData.Now - ClaimSla.BreachAfter;

        Assert.False(ClaimSla.IsBreached(ClaimStatus.Draft, lastUpdatedAt, TestData.Now));
        Assert.True(ClaimSla.IsBreached(ClaimStatus.Draft, lastUpdatedAt.AddTicks(-1), TestData.Now));
    }

    // A stale claim in an unwatched status is never in breach.
    [Theory]
    [InlineData(ClaimStatus.UnderInvestigation)]
    [InlineData(ClaimStatus.PendingPayment)]
    [InlineData(ClaimStatus.Closed)]
    [InlineData(ClaimStatus.Reopened)]
    [InlineData(ClaimStatus.Withdrawn)]
    public void IsBreached_UnwatchedStatus_NeverBreached(ClaimStatus status)
    {
        Assert.False(ClaimSla.IsBreached(status, TestData.Now.AddDays(-30), TestData.Now));
    }

    #endregion
}
