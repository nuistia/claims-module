using ClaimsModule.Domain.Claims.Enums;

namespace ClaimsModule.Application.Claims.ListClaims;

/// <summary>One dashboard row (spec 10.1, 11.1).</summary>
public sealed class ClaimSummaryDto
{
    public Guid Id { get; init; }

    public string ClaimNumber { get; init; } = null!;

    public string? PolicyNumber { get; init; }

    public string? ClientName { get; init; }

    public DateTimeOffset LossDate { get; init; }

    public string CauseOfLossCode { get; init; } = null!;

    /// <summary>Display name of the cause of loss; filled after the page is read.</summary>
    public string? CauseOfLossName { get; set; }

    public ClaimStatus Status { get; init; }

    public ClaimSeverity Severity { get; init; }

    public DateTimeOffset ReportedDate { get; init; }

    public Guid? AssignedHandlerId { get; init; }

    /// <summary>Filled after the page is read.</summary>
    public string? AssignedHandlerName { get; set; }

    /// <summary>Sum of the current balances of the claim's reserve components (decisions.md A23).</summary>
    public decimal TotalReserves { get; set; }

    public DateTimeOffset LastUpdatedAt { get; init; }

    /// <summary>Derived, never stored (decisions.md D4; spec 12.2).</summary>
    public bool IsSlaBreached { get; set; }
}
