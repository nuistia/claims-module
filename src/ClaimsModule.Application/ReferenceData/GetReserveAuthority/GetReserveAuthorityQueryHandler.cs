using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Common.Results;
using ClaimsModule.Domain.Reserves;

namespace ClaimsModule.Application.ReferenceData.GetReserveAuthority;

/// <summary>
/// Returns the limits of the <see cref="ReserveAuthorityPolicy"/> that the reserve handlers use. The policy is built
/// from the <c>ReserveAuthority</c> options at start-up (decisions.md B22), so the answer always matches the rules.
/// </summary>
internal sealed class GetReserveAuthorityQueryHandler : IQueryHandler<GetReserveAuthorityQuery, ReserveAuthorityDto>
{
    private readonly ReserveAuthorityPolicy _authority;

    public GetReserveAuthorityQueryHandler(ReserveAuthorityPolicy authority) => _authority = authority;

    public Task<Result<ReserveAuthorityDto>> Handle(GetReserveAuthorityQuery request, CancellationToken cancellationToken)
    {
        var limits = new ReserveAuthorityDto(
            _authority.AutoApprovalLimit,
            _authority.SupervisorLimit,
            _authority.ClaimTotalLimit,
            Money.DefaultCurrency);

        return Task.FromResult(Result.Success(limits));
    }
}
