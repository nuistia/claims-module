using ClaimsModule.Application.ReferenceData.GetReserveAuthority;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Reserves;

namespace ClaimsModule.Application.Tests.ReferenceData;

public class GetReserveAuthorityQueryHandlerTests
{
    #region Handle tests

    // Spec 6.3 and BR-R-05: the default policy carries the spec's limits.
    [Fact]
    public async Task Handle_DefaultPolicy_ReturnsSpecLimitsInUsd()
    {
        var handler = new GetReserveAuthorityQueryHandler(ReserveAuthorityPolicy.Default);

        var result = await handler.Handle(new GetReserveAuthorityQuery(), default);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            new ReserveAuthorityDto(10_000m, 100_000m, 10_000_000m, Money.DefaultCurrency),
            result.Value);
    }

    // The limits come from the policy built from the options, not from the constants.
    [Fact]
    public async Task Handle_ConfiguredPolicy_ReturnsItsLimits()
    {
        var handler = new GetReserveAuthorityQueryHandler(new ReserveAuthorityPolicy(500m, 5_000m, 50_000m));

        var result = await handler.Handle(new GetReserveAuthorityQuery(), default);

        Assert.Equal(new ReserveAuthorityDto(500m, 5_000m, 50_000m, Money.DefaultCurrency), result.Value);
    }

    #endregion
}
