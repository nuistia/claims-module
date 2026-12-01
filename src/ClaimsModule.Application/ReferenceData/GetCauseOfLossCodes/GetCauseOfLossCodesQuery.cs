using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.ReferenceData.Enums;

namespace ClaimsModule.Application.ReferenceData.GetCauseOfLossCodes;

/// <summary>Active cause of loss codes, optionally of one peril category (spec 10.3).</summary>
public sealed record GetCauseOfLossCodesQuery(PerilCategory? PerilCategory = null) : IQuery<IReadOnlyList<CauseOfLossCodeDto>>;
