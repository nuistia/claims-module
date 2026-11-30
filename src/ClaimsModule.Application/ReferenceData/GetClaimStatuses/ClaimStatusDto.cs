using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Users.Enums;

namespace ClaimsModule.Application.ReferenceData.GetClaimStatuses;

/// <summary>A claim status and where it can go next (spec 4.2, 10.3).</summary>
public sealed record ClaimStatusDto(ClaimStatus Status, IReadOnlyList<ClaimStatusTransitionDto> NextStatuses);

/// <summary>A permitted move and the lowest role that may make it.</summary>
public sealed record ClaimStatusTransitionDto(ClaimStatus Status, UserRole RequiredRole);
