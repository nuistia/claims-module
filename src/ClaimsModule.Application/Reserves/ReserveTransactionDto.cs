using ClaimsModule.Domain.Reserves.Enums;

namespace ClaimsModule.Application.Reserves;

/// <summary>One row of the reserve history (spec 9.6, 11.3: the Reserves tab's transaction table).</summary>
public sealed class ReserveTransactionDto
{
    public Guid Id { get; init; }

    public Guid ReserveComponentId { get; init; }

    /// <summary>Filled after the query from the transaction's component.</summary>
    public ReserveComponentType ComponentType { get; set; }

    public int ChangeSequence { get; init; }

    public ReserveTransactionType TransactionType { get; init; }

    /// <summary>The change: positive increases the balance, negative decreases it.</summary>
    public decimal Amount { get; init; }

    public string Currency { get; init; } = null!;

    /// <summary>The balance before the transaction; set when it is approved.</summary>
    public decimal? PreviousBalance { get; init; }

    /// <summary>The balance after the transaction; set when it is approved.</summary>
    public decimal? NewBalance { get; init; }

    public string ChangeReason { get; init; } = null!;

    public RequiredAuthority RequiredAuthority { get; init; }

    public ApprovalStatus ApprovalStatus { get; init; }

    public Guid SubmittedByUserId { get; init; }

    public string? SubmittedByName { get; set; }

    public DateTimeOffset SubmittedAt { get; init; }

    public Guid? ApprovedByUserId { get; init; }

    public string? ApprovedByName { get; set; }

    public DateTimeOffset? ApprovedAt { get; init; }

    public Guid? RejectedByUserId { get; init; }

    public string? RejectedByName { get; set; }

    public DateTimeOffset? RejectedAt { get; init; }

    public string? RejectionReason { get; init; }

    public DateTimeOffset? CancelledAt { get; init; }

    public PostingStatus PostingStatus { get; init; }

    public DateTimeOffset? PostedAt { get; init; }

    public string IdempotencyKey { get; init; } = null!;
}
