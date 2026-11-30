using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Enums;
using ClaimsModule.Domain.Users.Enums;

namespace ClaimsModule.Domain.Tests.Reserves;

public class ReserveAuthorityPolicyTests
{
    private static readonly ReserveAuthorityPolicy Policy = ReserveAuthorityPolicy.Default;

    #region Default tests

    // Spec 6.3 and BR-R-05: $10,000, $100,000 and $10,000,000.
    [Fact]
    public void Default_HasSpecLimits()
    {
        Assert.Equal(10_000m, Policy.AutoApprovalLimit);
        Assert.Equal(100_000m, Policy.SupervisorLimit);
        Assert.Equal(10_000_000m, Policy.ClaimTotalLimit);
    }

    #endregion

    #region Constructor tests

    [Fact]
    public void Constructor_NegativeAutoApprovalLimit_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ReserveAuthorityPolicy(-0.01m, 100_000m, 10_000_000m));
    }

    [Fact]
    public void Constructor_SupervisorLimitBelowAutoApprovalLimit_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ReserveAuthorityPolicy(10_000m, 9_999.99m, 10_000_000m));
    }

    [Fact]
    public void Constructor_ClaimTotalLimitBelowSupervisorLimit_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ReserveAuthorityPolicy(10_000m, 100_000m, 99_999.99m));
    }

    [Fact]
    public void Constructor_CustomLimits_AreUsed()
    {
        var policy = new ReserveAuthorityPolicy(5_000m, 50_000m, 1_000_000m);

        Assert.Equal(RequiredAuthority.Supervisor, policy.RequiredAuthorityFor(5_000.01m));
        Assert.Equal(RequiredAuthority.Manager, policy.RequiredAuthorityFor(50_000.01m));
    }

    #endregion

    #region RequiredAuthorityFor tests

    // Spec 6.3 / BR-R-02 boundaries: ≤ 10k auto, ≤ 100k supervisor, > 100k manager.
    // Decision B5: the absolute amount decides, so decreases use the same tiers.
    [Theory]
    [InlineData("0.01", RequiredAuthority.None)]
    [InlineData("9999.99", RequiredAuthority.None)]
    [InlineData("10000", RequiredAuthority.None)]
    [InlineData("10000.01", RequiredAuthority.Supervisor)]
    [InlineData("99999.99", RequiredAuthority.Supervisor)]
    [InlineData("100000", RequiredAuthority.Supervisor)]
    [InlineData("100000.01", RequiredAuthority.Manager)]
    [InlineData("10000000", RequiredAuthority.Manager)]
    [InlineData("-10000", RequiredAuthority.None)]
    [InlineData("-10000.01", RequiredAuthority.Supervisor)]
    [InlineData("-100000", RequiredAuthority.Supervisor)]
    [InlineData("-100000.01", RequiredAuthority.Manager)]
    public void RequiredAuthorityFor_Amount_ReturnsSpecTier(string amount, RequiredAuthority expected)
    {
        Assert.Equal(expected, Policy.RequiredAuthorityFor(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture)));
    }

    #endregion

    #region Covers tests

    // Spec 3 role table: supervisors approve up to $100k, managers above; handlers approve nothing.
    [Theory]
    [InlineData(UserRole.Handler, RequiredAuthority.None, true)]
    [InlineData(UserRole.Handler, RequiredAuthority.Supervisor, false)]
    [InlineData(UserRole.Handler, RequiredAuthority.Manager, false)]
    [InlineData(UserRole.Supervisor, RequiredAuthority.Supervisor, true)]
    [InlineData(UserRole.Supervisor, RequiredAuthority.Manager, false)]
    [InlineData(UserRole.Manager, RequiredAuthority.Supervisor, true)]
    [InlineData(UserRole.Manager, RequiredAuthority.Manager, true)]
    public void Covers_RoleAndAuthority_FollowsRoleTable(UserRole role, RequiredAuthority required, bool expected)
    {
        Assert.Equal(expected, ReserveAuthorityPolicy.Covers(role, required));
    }

    #endregion

    #region WouldExceedClaimTotal tests

    // BR-R-05 boundary: exactly $10M is allowed, one cent more is not.
    [Theory]
    [InlineData("9990000", "10000", false)]
    [InlineData("9990000", "10000.01", true)]
    [InlineData("0", "10000000", false)]
    [InlineData("0", "10000000.01", true)]
    public void WouldExceedClaimTotal_Increase_ChecksTheLimit(string total, string amount, bool expected)
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;

        Assert.Equal(
            expected,
            Policy.WouldExceedClaimTotal(ReserveComponentType.Indemnity, decimal.Parse(amount, culture), decimal.Parse(total, culture)));
    }

    // Decision B6: the total counts Indemnity, Expense and ALAE; SubrogationRecoverable isn't counted.
    [Theory]
    [InlineData(ReserveComponentType.Indemnity, true)]
    [InlineData(ReserveComponentType.Expense, true)]
    [InlineData(ReserveComponentType.ALAE, true)]
    [InlineData(ReserveComponentType.SubrogationRecoverable, false)]
    public void WouldExceedClaimTotal_ComponentType_OnlyCountedTypesExceed(ReserveComponentType type, bool expected)
    {
        Assert.Equal(expected, Policy.WouldExceedClaimTotal(type, 50_000m, 9_990_000m));
    }

    // A decrease never takes the total up, even when it is already above the limit.
    [Fact]
    public void WouldExceedClaimTotal_Decrease_IsFalse()
    {
        Assert.False(Policy.WouldExceedClaimTotal(ReserveComponentType.Indemnity, -5_000m, 10_500_000m));
    }

    #endregion
}
