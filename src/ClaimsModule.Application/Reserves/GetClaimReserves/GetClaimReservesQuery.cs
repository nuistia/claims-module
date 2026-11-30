using ClaimsModule.Application.Messaging;

namespace ClaimsModule.Application.Reserves.GetClaimReserves;

public sealed record GetClaimReservesQuery(Guid ClaimId) : IQuery<ClaimReservesDto>;
