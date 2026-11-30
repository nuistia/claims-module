using ClaimsModule.Domain.ReferenceData.Enums;

namespace ClaimsModule.Application.ReferenceData.GetCauseOfLossCodes;

public sealed class CauseOfLossCodeDto
{
    public string Code { get; init; } = null!;

    public string Name { get; init; } = null!;

    public PerilCategory PerilCategory { get; init; }

    public string? Description { get; init; }
}
