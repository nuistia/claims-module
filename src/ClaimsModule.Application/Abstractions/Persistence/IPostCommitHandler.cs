using ClaimsModule.Domain.Common;

namespace ClaimsModule.Application.Abstractions.Persistence;

/// <summary>
/// Work that must wait until the Unit of Work has committed, such as queuing a background job
/// (ARCHITECTURE.md, section 4.2; decisions.md A4). The Unit of Work calls every handler once per commit with all
/// the domain events of that commit; each handler picks the events it cares about.
/// </summary>
/// <remarks>
/// The data is already saved when this runs, so a failure here must not fail the request. The Unit of Work logs it
/// and carries on; a recurring job covers anything a handler couldn't do (the GL posting recovery job).
/// </remarks>
public interface IPostCommitHandler
{
    Task HandleAsync(IReadOnlyCollection<IDomainEvent> committedEvents, CancellationToken cancellationToken);
}
