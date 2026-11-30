using ClaimsModule.Application.Messaging;

namespace ClaimsModule.Application.ReferenceData.GetClaimStatuses;

/// <summary>Every claim status with its valid next statuses, read from the transition table (spec 10.3).</summary>
public sealed record GetClaimStatusesQuery : IQuery<IReadOnlyList<ClaimStatusDto>>;
