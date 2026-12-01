using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.BackgroundJobs;
using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Reserves.Events;

namespace ClaimsModule.Application.Reserves.GlPosting;

/// <summary>
/// Queues the GL posting job after the commit for every approved, auto-approved or retried transaction
/// (spec 6.3, 6.4 step 8, 12.1; BR-R-02: never before the approval).
/// </summary>
internal sealed class EnqueueGlPostingAfterCommit : IPostCommitHandler
{
    private readonly IBackgroundJobScheduler _scheduler;
    private readonly ICurrentUser _currentUser;
    private readonly ICorrelationContext _correlationContext;

    public EnqueueGlPostingAfterCommit(
        IBackgroundJobScheduler scheduler, ICurrentUser currentUser, ICorrelationContext correlationContext)
    {
        _scheduler = scheduler;
        _currentUser = currentUser;
        _correlationContext = correlationContext;
    }

    public Task HandleAsync(IReadOnlyCollection<IDomainEvent> committedEvents, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(committedEvents);

        foreach (var domainEvent in committedEvents)
        {
            var request = domainEvent switch
            {
                ReserveTransactionAutoApproved e => Request(e.TransactionId, e.ClaimId, e.IdempotencyKey),
                ReserveTransactionApproved e => Request(e.TransactionId, e.ClaimId, e.IdempotencyKey),
                ReserveTransactionPostingRetried e => Request(e.TransactionId, e.ClaimId, e.IdempotencyKey),
                _ => null,
            };

            if (request is not null)
            {
                _scheduler.EnqueueGlPosting(request);
            }
        }

        return Task.CompletedTask;
    }

    private GlPostingJobRequest Request(Guid transactionId, Guid claimId, string idempotencyKey) =>
        new(transactionId, claimId, idempotencyKey, _currentUser.OrganizationEntityId, _correlationContext.CorrelationId);
}
