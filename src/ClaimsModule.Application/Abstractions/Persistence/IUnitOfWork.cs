namespace ClaimsModule.Application.Abstractions.Persistence;

/// <summary>
/// Saves one command's changes in one database transaction, together with the audit entries
/// written by the domain event handlers (ARCHITECTURE.md, section 4.2; decisions.md T2).
/// </summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Dispatches pending domain events, then saves. Runs in its own transaction unless one is
    /// already open through <see cref="ExecuteInTransactionAsync"/>.
    /// </summary>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Runs <paramref name="work"/> and the final save in one transaction, retried as a whole on
    /// transient failures. Needed when the work itself writes to the database before the save,
    /// for example allocating a claim number.
    /// </summary>
    /// <remarks>
    /// On a retry the change tracker is cleared before <paramref name="work"/> runs again, so the work must load
    /// or create everything it changes inside the delegate, not before the call (decisions.md A22).
    /// </remarks>
    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> work, CancellationToken cancellationToken = default);
}
