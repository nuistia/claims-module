using ClaimsModule.Application.Reserves.GlPosting;
using ClaimsModule.Application.Tests.TestDoubles;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Enums;
using ClaimsModule.Domain.Reserves.Events;

namespace ClaimsModule.Application.Tests.Reserves;

/// <summary>
/// The GL posting is queued after commit only for approved, auto-approved and retried transactions (spec 6.3, 6.4,
/// 12.1; BR-R-02), and the simulated journal has the spec's accounts (spec 6.5).
/// </summary>
public class GlPostingTests
{
    private static readonly Guid ClaimId = Guid.NewGuid();
    private static readonly Guid ComponentId = Guid.NewGuid();
    private static readonly Guid TransactionId = Guid.NewGuid();
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid CorrelationId = Guid.NewGuid();
    private static readonly DateTimeOffset OccurredAt = new(2026, 11, 30, 10, 15, 0, TimeSpan.Zero);
    private static readonly string IdempotencyKey = PostingIdempotencyKey.Create(ComponentId, 3);

    private readonly FakeBackgroundJobScheduler _scheduler = new();
    private readonly FakeCurrentUser _currentUser = new(UserId);

    #region EnqueueGlPostingAfterCommit tests

    public static TheoryData<IDomainEvent> PostingEvents() => new()
    {
        new ReserveTransactionAutoApproved(ClaimId, ComponentId, TransactionId, IdempotencyKey, 4_000m, 4_000m, OccurredAt),
        new ReserveTransactionApproved(ClaimId, ComponentId, TransactionId, IdempotencyKey, 40_000m, 40_000m, UserId, OccurredAt),
        new ReserveTransactionPostingRetried(ClaimId, ComponentId, TransactionId, IdempotencyKey, UserId, OccurredAt),
    };

    [Theory]
    [MemberData(nameof(PostingEvents))]
    public async Task HandleAsync_ApprovedOrRetried_QueuesOnePostingWithSpecInputAndTenant(IDomainEvent domainEvent)
    {
        await Handler().HandleAsync([domainEvent], default);

        var request = Assert.Single(_scheduler.GlPostings);
        Assert.Equal(TransactionId, request.ReserveTransactionId);
        Assert.Equal(ClaimId, request.ClaimId);
        Assert.Equal(IdempotencyKey, request.IdempotencyKey);
        Assert.Equal(_currentUser.OrganizationEntityId, request.OrganizationEntityId);
        Assert.Equal(CorrelationId, request.CorrelationId);
    }

    // BR-R-02: no posting before approval; nothing for a rejection or a retraction either.
    [Fact]
    public async Task HandleAsync_SubmittedRejectedOrRetracted_QueuesNothing()
    {
        IDomainEvent[] events =
        [
            new ReserveTransactionSubmitted(
                ClaimId, ComponentId, TransactionId, ReserveComponentType.Indemnity, ReserveTransactionType.Add, 50_000m, "USD",
                RequiredAuthority.Supervisor, UserId, false, OccurredAt),
            new ReserveTransactionRejected(ClaimId, ComponentId, TransactionId, 50_000m, UserId, "Too high.", OccurredAt),
            new ReserveTransactionRetracted(ClaimId, ComponentId, TransactionId, 50_000m, UserId, OccurredAt),
        ];

        await Handler().HandleAsync(events, default);

        Assert.Empty(_scheduler.GlPostings);
    }

    [Fact]
    public async Task HandleAsync_SeveralApprovals_QueuesOnePostingEach()
    {
        var otherTransaction = Guid.NewGuid();
        IDomainEvent[] events =
        [
            new ReserveTransactionAutoApproved(ClaimId, ComponentId, TransactionId, IdempotencyKey, 1_000m, 1_000m, OccurredAt),
            new ReserveTransactionAutoApproved(
                ClaimId, ComponentId, otherTransaction, PostingIdempotencyKey.Create(ComponentId, 4), 2_000m, 3_000m, OccurredAt),
        ];

        await Handler().HandleAsync(events, default);

        Assert.Equal([TransactionId, otherTransaction], _scheduler.GlPostings.Select(r => r.ReserveTransactionId));
    }

    #endregion

    #region GlJournal tests

    // Spec 6.5: an increase is DR Change in Outstanding Reserves / CR Outstanding Loss Reserves.
    [Fact]
    public void For_Increase_DebitsChangeAndCreditsOutstanding()
    {
        var entry = GlJournal.For(ReserveComponentType.Indemnity, 10_000m, "USD");

        Assert.Equal(GlJournal.ChangeInOutstandingReserves, entry.Debit);
        Assert.Equal(GlJournal.OutstandingLossReserves, entry.Credit);
        Assert.Equal(10_000m, entry.Amount);
        Assert.Equal(
            "Simulated GL posting: DR Change in Outstanding Reserves / CR Outstanding Loss Reserves, Amount = 10,000.00 USD.",
            entry.Describe());
    }

    // Decisions B24: a decrease is the opposite entry with a positive amount.
    [Fact]
    public void For_Decrease_ReversesAccountsWithPositiveAmount()
    {
        var entry = GlJournal.For(ReserveComponentType.Expense, -2_500.5m, "USD");

        Assert.Equal(GlJournal.OutstandingLossReserves, entry.Debit);
        Assert.Equal(GlJournal.ChangeInOutstandingReserves, entry.Credit);
        Assert.Equal(2_500.5m, entry.Amount);
    }

    #endregion

    private EnqueueGlPostingAfterCommit Handler() => new(_scheduler, _currentUser, new FakeCorrelationContext(CorrelationId));
}
