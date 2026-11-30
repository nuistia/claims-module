using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Claims.Events;
using ClaimsModule.Domain.Common.Enums;
using ClaimsModule.Domain.Tests.Reserves;
using ClaimsModule.Domain.Users.Enums;

namespace ClaimsModule.Domain.Tests.Claims;

public class ClaimReserveLimitOverrideTests
{
    #region SetReserveLimitOverride tests

    // BR-R-05 / spec 3: a Manager sets the override flag; it is audited and touches the claim's row version.
    [Fact]
    public void SetReserveLimitOverride_ByManager_SetsFlagAndRaisesEvent()
    {
        var claim = TestData.NewClaim(TestData.MeridianPolicy());
        claim.ClearDomainEvents();

        var result = claim.SetReserveLimitOverride(TestData.ManagerId, UserRole.Manager, TestData.Now);

        Assert.True(result.IsSuccess);
        Assert.True(claim.ReserveLimitOverride);
        Assert.Equal(1, claim.ReserveVersion);
        var set = Assert.IsType<ReserveLimitOverrideSet>(Assert.Single(claim.DomainEvents));
        Assert.Equal(TestData.ManagerId, set.SetByUserId);
    }

    // Spec 3: only a Manager may set the flag.
    [Theory]
    [InlineData(UserRole.Handler)]
    [InlineData(UserRole.Supervisor)]
    public void SetReserveLimitOverride_BelowManager_IsForbidden(UserRole role)
    {
        var claim = TestData.NewClaim(TestData.MeridianPolicy());

        var result = claim.SetReserveLimitOverride(TestData.SupervisorId, role, TestData.Now);

        Assert.Equal("Claim.ReserveLimitOverride.RoleNotAllowed", result.Error.Code);
        Assert.Equal(ErrorType.Forbidden, result.Error.Type);
        Assert.False(claim.ReserveLimitOverride);
    }

    [Fact]
    public void SetReserveLimitOverride_AlreadySet_SucceedsWithoutNewEvent()
    {
        var claim = TestData.NewClaim(TestData.MeridianPolicy());
        claim.SetReserveLimitOverride(TestData.ManagerId, UserRole.Manager, TestData.Now);
        claim.ClearDomainEvents();

        var result = claim.SetReserveLimitOverride(TestData.ManagerId, UserRole.Manager, TestData.Now);

        Assert.True(result.IsSuccess);
        Assert.Empty(claim.DomainEvents);
        Assert.Equal(1, claim.ReserveVersion);
    }

    // Decision B14: a locked claim can't be changed.
    [Fact]
    public void SetReserveLimitOverride_LockedClaim_Fails()
    {
        var claim = new ReserveScenario().WithLockedClaim(ClaimStatus.Closed).Claim;

        var result = claim.SetReserveLimitOverride(TestData.ManagerId, UserRole.Manager, TestData.Now);

        Assert.Equal("Claim.Locked", result.Error.Code);
    }

    #endregion
}
