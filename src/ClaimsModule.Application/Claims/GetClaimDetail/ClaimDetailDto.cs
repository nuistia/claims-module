using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Documents.Enums;
using ClaimsModule.Domain.Reserves.Enums;

namespace ClaimsModule.Application.Claims.GetClaimDetail;

/// <summary>
/// The claim detail screen in one call (spec 10.1, 11.3): header, loss event, parties, risk objects, validation
/// issues, reserve summary, document list and the latest audit entries.
/// </summary>
public sealed class ClaimDetailDto
{
    public Guid Id { get; init; }

    public string ClaimNumber { get; init; } = null!;

    public Guid? PolicyId { get; init; }

    public string? PolicyNumber { get; init; }

    public string? ClientName { get; init; }

    public ClaimStatus Status { get; init; }

    public ClaimSeverity Severity { get; init; }

    public DateTimeOffset ReportedDate { get; init; }

    public Guid? AssignedHandlerId { get; init; }

    public string? AssignedHandlerName { get; set; }

    public DateTimeOffset? ClosedAt { get; init; }

    public string? ClosureReason { get; init; }

    public string? Notes { get; init; }

    public bool ReserveLimitOverride { get; init; }

    public DateTimeOffset LastUpdatedAt { get; init; }

    /// <summary>Derived, never stored (decisions.md D4; spec 12.2).</summary>
    public bool IsSlaBreached { get; set; }

    public LossEventDto LossEvent { get; init; } = null!;

    public IReadOnlyList<ClaimPartyDto> Parties { get; init; } = [];

    public IReadOnlyList<RiskObjectDto> RiskObjects { get; init; } = [];

    public IReadOnlyList<ValidationIssueDto> ValidationIssues { get; init; } = [];

    /// <summary>See <c>ClaimSummaryDto.TotalReserves</c> (decisions.md A23).</summary>
    public decimal TotalReserves { get; set; }

    public IReadOnlyList<ReserveComponentSummaryDto> Reserves { get; set; } = [];

    /// <summary>Metadata only; download links come from the documents endpoint.</summary>
    public IReadOnlyList<ClaimDocumentDto> Documents { get; set; } = [];

    /// <summary>The newest entries first; the full log is paged on its own endpoint.</summary>
    public IReadOnlyList<AuditEntryDto> RecentAuditEntries { get; set; } = [];
}

public sealed class LossEventDto
{
    public DateTimeOffset LossDate { get; init; }

    public string LossDescription { get; init; } = null!;

    public string? LossLocation { get; init; }

    public string CauseOfLossCode { get; init; } = null!;

    public string? CauseOfLossName { get; set; }

    public decimal? EstimatedLossAmount { get; init; }

    public string? EstimatedLossCurrency { get; init; }

    public DateTimeOffset ReportDate { get; init; }

    public string? PoliceReportNumber { get; init; }
}

public sealed class ClaimPartyDto
{
    public Guid Id { get; init; }

    public PartyRole PartyRole { get; init; }

    public PartyType PartyType { get; init; }

    public string? FirstName { get; init; }

    public string? LastName { get; init; }

    public string? CompanyName { get; init; }

    public string? ContactEmail { get; init; }

    public string? ContactPhone { get; init; }

    public string? Notes { get; init; }

    public bool IsActive { get; init; }
}

public sealed class RiskObjectDto
{
    public Guid Id { get; init; }

    public AssetType AssetType { get; init; }

    public string AssetDescription { get; init; } = null!;

    public string? DamageDescription { get; init; }

    public string? AssetReference { get; init; }

    public bool IsPrimary { get; init; }
}

public sealed class ValidationIssueDto
{
    public Guid Id { get; init; }

    public string Code { get; init; } = null!;

    public ValidationSeverity Severity { get; init; }

    public string Message { get; init; } = null!;

    public ValidationIssueStatus Status { get; init; }

    public DateTimeOffset RaisedAt { get; init; }

    public DateTimeOffset? AcknowledgedAt { get; init; }

    public DateTimeOffset? ResolvedAt { get; init; }

    public DateTimeOffset? WaivedAt { get; init; }

    public string? WaiveReason { get; init; }
}

/// <summary>One summary card on the Reserves tab (spec 11.3).</summary>
public sealed class ReserveComponentSummaryDto
{
    public Guid Id { get; init; }

    public ReserveComponentType ComponentType { get; init; }

    public string Currency { get; init; } = null!;

    public decimal CurrentAmount { get; init; }

    /// <summary>Sum of the transactions waiting for approval.</summary>
    public decimal PendingAmount { get; init; }

    public ReserveComponentStatus Status { get; init; }
}

public sealed class ClaimDocumentDto
{
    public Guid Id { get; init; }

    public DocumentType DocumentType { get; init; }

    public string DocumentName { get; init; } = null!;

    public string ContentType { get; init; } = null!;

    public long FileSizeBytes { get; init; }

    public DateTimeOffset UploadedAt { get; init; }

    public Guid UploadedByUserId { get; init; }
}

public sealed class AuditEntryDto
{
    public Guid Id { get; init; }

    public string EventType { get; init; } = null!;

    public string Description { get; init; } = null!;

    public string? OldValue { get; init; }

    public string? NewValue { get; init; }

    public Guid? RelatedEntityId { get; init; }

    public string? RelatedEntityType { get; init; }

    public Guid? CorrelationId { get; init; }

    public DateTimeOffset CreatedAt { get; init; }

    public Guid? CreatedByUserId { get; init; }

    /// <summary>The user's display name; null for system work (background jobs).</summary>
    public string? CreatedByName { get; set; }
}
