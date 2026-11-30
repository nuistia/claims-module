using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Domain.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence;

/// <summary>
/// One command, one transaction (decisions.md T2; ARCHITECTURE.md, section 4.2). Before saving, it publishes
/// the domain events raised by the tracked aggregates; their handlers add audit entries to the same context,
/// so the audit log is saved atomically with the change it describes.
/// </summary>
/// <remarks>
/// The whole transaction runs inside EF Core's execution strategy, so a transient Azure SQL failure retries
/// all of it. Changes are accepted only after the commit, so a retry saves them again.
/// Enqueuing jobs after the commit (<c>IPostCommitHandler</c>) arrives with the background jobs.
/// </remarks>
internal sealed class UnitOfWork : IUnitOfWork
{
    private readonly ClaimsDbContext _dbContext;
    private readonly IPublisher _publisher;

    public UnitOfWork(ClaimsDbContext dbContext, IPublisher publisher)
    {
        _dbContext = dbContext;
        _publisher = publisher;
    }

    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        // Already inside ExecuteInTransactionAsync: that call commits and accepts the changes.
        if (_dbContext.Database.CurrentTransaction is not null)
        {
            return await DispatchEventsAndSaveAsync(cancellationToken);
        }

        var strategy = _dbContext.Database.CreateExecutionStrategy();
        int saved = await strategy.ExecuteAsync(
            async ct =>
            {
                await using var transaction = await _dbContext.Database.BeginTransactionAsync(ct);
                int count = await DispatchEventsAndSaveAsync(ct);
                await transaction.CommitAsync(ct);
                return count;
            },
            cancellationToken);

        _dbContext.ChangeTracker.AcceptAllChanges();
        return saved;
    }

    public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> work, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(work);

        var strategy = _dbContext.Database.CreateExecutionStrategy();
        bool isRetry = false;
        await strategy.ExecuteAsync(
            async ct =>
            {
                // A retry starts from a clean change tracker, so entities the failed attempt created (a claim with
                // the number it was given, its audit entries) are not saved twice. The work therefore loads or
                // creates everything it changes itself (decisions.md A22).
                if (isRetry)
                {
                    _dbContext.ChangeTracker.Clear();
                }

                isRetry = true;

                await using var transaction = await _dbContext.Database.BeginTransactionAsync(ct);
                await work(ct);
                await DispatchEventsAndSaveAsync(ct);
                await transaction.CommitAsync(ct);
            },
            cancellationToken);

        _dbContext.ChangeTracker.AcceptAllChanges();
    }

    /// <summary>
    /// Publishes events until none are left (a handler may cause new ones), then saves without accepting
    /// the changes, so a retried transaction can save them again.
    /// </summary>
    private async Task<int> DispatchEventsAndSaveAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            var aggregates = _dbContext.ChangeTracker
                .Entries<AggregateRoot>()
                .Select(entry => entry.Entity)
                .Where(aggregate => aggregate.DomainEvents.Count > 0)
                .ToList();

            if (aggregates.Count == 0)
            {
                break;
            }

            var domainEvents = aggregates.SelectMany(aggregate => aggregate.DomainEvents).ToList();
            aggregates.ForEach(aggregate => aggregate.ClearDomainEvents());

            foreach (var domainEvent in domainEvents)
            {
                await _publisher.Publish(domainEvent, cancellationToken);
            }
        }

        return await _dbContext.SaveChangesAsync(acceptAllChangesOnSuccess: false, cancellationToken);
    }
}
