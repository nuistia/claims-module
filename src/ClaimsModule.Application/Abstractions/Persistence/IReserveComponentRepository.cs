using ClaimsModule.Domain.Reserves;

namespace ClaimsModule.Application.Abstractions.Persistence;

/// <summary>Loads and adds ReserveComponent aggregates for commands.</summary>
public interface IReserveComponentRepository
{
    /// <summary>Loads every reserve component of a claim, each with its transactions.</summary>
    Task<IReadOnlyList<ReserveComponent>> ListByClaimAsync(Guid claimId, CancellationToken cancellationToken = default);

    void Add(ReserveComponent component);
}
