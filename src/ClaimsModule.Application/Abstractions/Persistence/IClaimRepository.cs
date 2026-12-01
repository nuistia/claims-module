using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Application.Abstractions.Persistence;

/// <summary>Loads and adds Claim aggregates for commands. Queries read through their own read model instead.</summary>
public interface IClaimRepository
{
    /// <summary>Loads the claim with its loss event, parties, risk objects and validation issues.</summary>
    Task<Claim?> GetByIdAsync(Guid claimId, CancellationToken cancellationToken = default);

    void Add(Claim claim);
}
