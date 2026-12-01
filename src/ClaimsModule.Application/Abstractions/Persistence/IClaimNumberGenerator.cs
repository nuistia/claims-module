using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Application.Abstractions.Persistence;

/// <summary>
/// Allocates the next claim number for the current organisation and year (BR-C-04; ARCHITECTURE.md, section 4.4).
/// </summary>
public interface IClaimNumberGenerator
{
    /// <summary>
    /// Takes the next number atomically. Must run inside <see cref="IUnitOfWork.ExecuteInTransactionAsync"/>,
    /// so a rollback also rolls back the counter and numbers have no gaps.
    /// </summary>
    Task<ClaimNumber> NextAsync(int year, CancellationToken cancellationToken = default);
}
