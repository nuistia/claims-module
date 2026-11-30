using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Domain.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ClaimsModule.Persistence;

/// <summary>
/// One command, one transaction (decisions.md T2; ARCHITECTURE.md, section 4.2). Before saving, it publishes
/// the domain events raised by the tracked aggregates; their handlers add audit entries to the same context,
/// so the audit log is saved atomically with the change it describes.
/// </summary>
/// <remarks>
/// The whole transaction runs inside EF Core's execution strategy, so a transient Azure SQL failure retries
/// all of it. Changes are accepted only after the commit, so a retry saves them again.
/// After the commit, the <see cref="IPostCommitHandler"/>s get every event of that commit; they queue the GL posting
/// jobs (decisions.md A4). A handler failure is logged, not thrown: the data is already committed, and the recovery
/// job queues any posting that was missed.
/// </remarks>
internal sealed partial class UnitOfWork : IUnitOfWork
{
    private readonly ClaimsDbContext _dbContext;
    private readonly IPublisher _publisher;
    private readonly IEnumerable<IPostCommitHandler> _postCommitHandlers;
    private readonly ILogger<UnitOfWork> _logger;

    /// <summary>The events dispatched in the current transaction, handed to the post-commit handlers after it commits.</summary>
    private readonly List<IDomainEvent> _dispatchedEvents = [];

    public UnitOfWork(
        ClaimsDbContext dbContext,
        IPublisher publisher,
        IEnumerable<IPostCommitHandler> postCommitHandlers,
        ILogger<UnitOfWork> logger)
    {
        _dbContext = dbContext;
        _publisher = publisher;
        _postCommitHandlers = postCommitHandlers;
        _logger = logger;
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
        await RunPostCommitHandlersAsync(cancellationToken);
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
                    _dispatchedEvents.Clear();
                }

                isRetry = true;

                await using var transaction = await _dbContext.Database.BeginTransactionAsync(ct);
                await work(ct);
                await DispatchEventsAndSaveAsync(ct);
                await transaction.CommitAsync(ct);
            },
            cancellationToken);

        _dbContext.ChangeTracker.AcceptAllChanges();
        await RunPostCommitHandlersAsync(cancellationToken);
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

            _dispatchedEvents.AddRange(domainEvents);
        }

        return await _dbContext.SaveChangesAsync(acceptAllChangesOnSuccess: false, cancellationToken);
    }

    /// <summary>
    /// Hands the committed events to the post-commit handlers. A failure must not fail the request, because the
    /// change is already committed: it is logged, and the GL posting recovery job queues what was missed.
    /// </summary>
    private async Task RunPostCommitHandlersAsync(CancellationToken cancellationToken)
    {
        if (_dispatchedEvents.Count == 0)
        {
            return;
        }

        var committedEvents = _dispatchedEvents.ToList();
        _dispatchedEvents.Clear();

        foreach (var handler in _postCommitHandlers)
        {
            try
            {
                await handler.HandleAsync(committedEvents, cancellationToken);
            }
#pragma warning disable CA1031 // Any failure after the commit is logged; the recovery job covers it (decisions.md A4).
            catch (Exception exception)
#pragma warning restore CA1031
            {
                LogPostCommitHandlerFailed(exception, handler.GetType().Name);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Post-commit handler {Handler} failed; the recovery job will catch up.")]
    private partial void LogPostCommitHandlerFailed(Exception exception, string handler);
}
