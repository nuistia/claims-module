using ClaimsModule.Application.Messaging;

namespace ClaimsModule.Application.Claims.GetClaimDetail;

/// <summary>Full claim detail (spec 10.1).</summary>
public sealed record GetClaimDetailQuery(Guid ClaimId) : IQuery<ClaimDetailDto>;
