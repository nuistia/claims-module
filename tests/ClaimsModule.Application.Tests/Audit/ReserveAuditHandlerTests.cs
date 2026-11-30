using System.Text.Json;
using ClaimsModule.Application.Abstractions.Audit;
using ClaimsModule.Application.Audit.EventHandlers;
using ClaimsModule.Application.Tests.TestDoubles;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Claims.Events;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Enums;
using ClaimsModule.Domain.Reserves.Events;

namespace ClaimsModule.Application.Tests.Audit;

/// <summary>
/// Each reserve event writes exactly one audit entry with its spec 14.1 type (BR-A-02), linked to the reserve
/// transaction it is about.
/// </summary>
public class ReserveAuditHandlerTests
{
    private static readonly Guid ClaimId = Guid.NewGuid();
    private static readonly Guid ComponentId = Guid.NewGuid();
    private static readonly Guid TransactionId = Guid.NewGuid();
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly DateTimeOffset OccurredAt = new(2026, 11, 30, 10, 15, 0, TimeSpan.Zero);
    private static readonly string IdempotencyKey = PostingIdempotencyKey.Create(ComponentId, 1);

    private readonly FakeAuditLogService _auditLog = new();

    #region ReserveTransactionSubmittedAuditHandler tests

    [Theory]
    [InlineData(ReserveTransactionType.Add, RequiredAuthority.None, false)]
    [InlineData(ReserveTransactionType.Adjust, RequiredAuthority.Supervisor, false)]
    [InlineData(ReserveTransactionType.Reverse, RequiredAuthority.Manager, true)]
    public async Task Submitted_WritesReserveCreatedWithTransactionDetails(
        ReserveTransactionType type, RequiredAuthority authority, bool exceedsClaimLimit)
    {
        await new ReserveTransactionSubmittedAuditHandler(_auditLog).Handle(
            new ReserveTransactionSubmitted(
                ClaimId, ComponentId, TransactionId, ReserveComponentType.Expense, type, 25_000m, "USD", authority, UserId,
                exceedsClaimLimit, OccurredAt),
            default);

        var entry = AssertSingleTransactionEntry(AuditEventTypes.ReserveCreated);
        var newValue = Parse(entry.NewValue);
        Assert.Equal("Expense", newValue.GetProperty("componentType").GetString());
        Assert.Equal(type.ToString(), newValue.GetProperty("transactionType").GetString());
        Assert.Equal(25_000m, newValue.GetProperty("amount").GetDecimal());
        Assert.Equal(authority.ToString(), newValue.GetProperty("requiredAuthority").GetString());
        Assert.Equal(exceedsClaimLimit, newValue.GetProperty("exceedsClaimLimit").GetBoolean());
    }

    #endregion

    #region ReserveTransactionAutoApprovedAuditHandler tests

    [Fact]
    public async Task AutoApproved_WritesReserveAutoApprovedWithBalances()
    {
        await new ReserveTransactionAutoApprovedAuditHandler(_auditLog).Handle(
            new ReserveTransactionAutoApproved(ClaimId, ComponentId, TransactionId, IdempotencyKey, 4_000m, 10_000m, OccurredAt), default);

        var entry = AssertSingleTransactionEntry(AuditEventTypes.ReserveAutoApproved);
        Assert.Equal(6_000m, Parse(entry.OldValue).GetProperty("balance").GetDecimal());
        Assert.Equal(10_000m, Parse(entry.NewValue).GetProperty("balance").GetDecimal());
    }

    #endregion

    #region ReserveTransactionApprovedAuditHandler tests

    // A decrease (decisions.md B5) shows the balance going down.
    [Fact]
    public async Task Approved_WritesReserveApprovedWithBalances()
    {
        await new ReserveTransactionApprovedAuditHandler(_auditLog).Handle(
            new ReserveTransactionApproved(ClaimId, ComponentId, TransactionId, IdempotencyKey, -20_000m, 30_000m, UserId, OccurredAt), default);

        var entry = AssertSingleTransactionEntry(AuditEventTypes.ReserveApproved);
        Assert.Equal(50_000m, Parse(entry.OldValue).GetProperty("balance").GetDecimal());
        Assert.Equal(30_000m, Parse(entry.NewValue).GetProperty("balance").GetDecimal());
    }

    #endregion

    #region ReserveTransactionPostingRetriedAuditHandler tests

    // Spec 11.3 retry button; our audit type, linked to the transaction, with its posting key.
    [Fact]
    public async Task PostingRetried_WritesRetryRequestedWithIdempotencyKey()
    {
        await new ReserveTransactionPostingRetriedAuditHandler(_auditLog).Handle(
            new ReserveTransactionPostingRetried(ClaimId, ComponentId, TransactionId, IdempotencyKey, UserId, OccurredAt), default);

        var entry = AssertSingleTransactionEntry(AuditEventTypes.GlPostingRetryRequested);
        Assert.Equal(IdempotencyKey, Parse(entry.NewValue).GetProperty("idempotencyKey").GetString());
    }

    #endregion

    #region ReserveTransactionRejectedAuditHandler tests

    // Spec 14.1: OldValue includes the rejection reason.
    [Fact]
    public async Task Rejected_WritesReserveRejectedWithReasonInOldValue()
    {
        await new ReserveTransactionRejectedAuditHandler(_auditLog).Handle(
            new ReserveTransactionRejected(ClaimId, ComponentId, TransactionId, 50_000m, UserId, "Not supported by the estimate.", OccurredAt),
            default);

        var entry = AssertSingleTransactionEntry(AuditEventTypes.ReserveRejected);
        var oldValue = Parse(entry.OldValue);
        Assert.Equal("Not supported by the estimate.", oldValue.GetProperty("rejectionReason").GetString());
        Assert.Equal("PendingApproval", oldValue.GetProperty("approvalStatus").GetString());
        Assert.Equal("Rejected", Parse(entry.NewValue).GetProperty("approvalStatus").GetString());
    }

    #endregion

    #region ReserveTransactionRetractedAuditHandler tests

    [Fact]
    public async Task Retracted_WritesReserveRetractedWithCancelledStatus()
    {
        await new ReserveTransactionRetractedAuditHandler(_auditLog).Handle(
            new ReserveTransactionRetracted(ClaimId, ComponentId, TransactionId, 50_000m, UserId, OccurredAt), default);

        var entry = AssertSingleTransactionEntry(AuditEventTypes.ReserveRetracted);
        Assert.Equal("PendingApproval", Parse(entry.OldValue).GetProperty("approvalStatus").GetString());
        Assert.Equal("Cancelled", Parse(entry.NewValue).GetProperty("approvalStatus").GetString());
    }

    #endregion

    #region ReserveLimitOverrideSetAuditHandler tests

    [Fact]
    public async Task LimitOverrideSet_WritesOverrideEntryForClaim()
    {
        await new ReserveLimitOverrideSetAuditHandler(_auditLog).Handle(new ReserveLimitOverrideSet(ClaimId, UserId, OccurredAt), default);

        var entry = Assert.Single(_auditLog.Entries);
        Assert.Equal(AuditEventTypes.ReserveLimitOverrideSet, entry.EventType);
        Assert.Equal(ClaimId, entry.ClaimId);
        Assert.Equal(OccurredAt, entry.OccurredAt);
        Assert.Null(entry.RelatedEntityId);
        Assert.False(Parse(entry.OldValue).GetProperty("reserveLimitOverride").GetBoolean());
        Assert.True(Parse(entry.NewValue).GetProperty("reserveLimitOverride").GetBoolean());
    }

    #endregion

    private AuditEntry AssertSingleTransactionEntry(string eventType)
    {
        var entry = Assert.Single(_auditLog.Entries);
        Assert.Equal(eventType, entry.EventType);
        Assert.Equal(ClaimId, entry.ClaimId);
        Assert.Equal(OccurredAt, entry.OccurredAt);
        Assert.Equal(TransactionId, entry.RelatedEntityId);
        Assert.Equal(nameof(ReserveTransaction), entry.RelatedEntityType);
        Assert.False(string.IsNullOrWhiteSpace(entry.Description));
        return entry;
    }

    private static JsonElement Parse(string? json)
    {
        Assert.NotNull(json);
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}
