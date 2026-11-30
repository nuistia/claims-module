using ClaimsModule.Domain.Reserves;

namespace ClaimsModule.Application.Abstractions.Persistence;

/// <summary>Loads and adds ReserveComponent aggregates for commands.</summary>
public interface IReserveComponentRepository
{
    /// <summary>Loads every reserve component of a claim, each with its transactions.</summary>
    Task<IReadOnlyList<ReserveComponent>> ListByClaimAsync(Guid claimId, CancellationToken cancellationToken = default);

    void Add(ReserveComponent component);

    /// <summary>
    /// GL posting as one conditional update: sets the transaction to Posted, with the job id and time, only if it is
    /// Pending and has this idempotency key (BR-R-06; decisions.md A6). Runs at once, inside the open transaction.
    /// </summary>
    /// <returns>True when a row changed; false when it was already posted or isn't waiting to post.</returns>
    Task<bool> TryMarkPostedAsync(
        Guid transactionId, string idempotencyKey, string? jobId, DateTimeOffset postedAt, CancellationToken cancellationToken = default);

    /// <summary>Like <see cref="TryMarkPostedAsync"/>, but from Pending to Failed (spec 12.1, failure handling).</summary>
    Task<bool> TryMarkPostingFailedAsync(
        Guid transactionId, string idempotencyKey, string? jobId, DateTimeOffset failedAt, CancellationToken cancellationToken = default);
}
