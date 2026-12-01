using ClaimsModule.Application.Messaging;

namespace ClaimsModule.Application.ReferenceData.GetReserveAuthority;

/// <summary>The reserve authority limits the API applies, read from the <c>ReserveAuthority</c> options.</summary>
public sealed record GetReserveAuthorityQuery : IQuery<ReserveAuthorityDto>;
