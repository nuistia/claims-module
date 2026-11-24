using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Domain.Claims;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence.ClaimNumbers;

/// <summary>
/// Hands out claim numbers from the <c>ClaimNumberSequences</c> counter (BR-C-04; ARCHITECTURE.md, section 4.4).
/// </summary>
/// <remarks>
/// One MERGE both creates the year's row and increments it. <c>HOLDLOCK</c> keeps the row (or the gap where it
/// will go) locked until the surrounding transaction ends, so two requests can't get the same number, and a
/// rollback also undoes the increment, so numbers have no gaps.
/// </remarks>
internal sealed class ClaimNumberGenerator : IClaimNumberGenerator
{
    private readonly ClaimsDbContext _dbContext;
    private readonly ICurrentUser _currentUser;

    public ClaimNumberGenerator(ClaimsDbContext dbContext, ICurrentUser currentUser)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
    }

    public async Task<ClaimNumber> NextAsync(int year, CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "Claim numbers must be allocated inside IUnitOfWork.ExecuteInTransactionAsync, so a rollback leaves no gap.");
        }

        var organizationId = _currentUser.OrganizationEntityId;

        // ToListAsync, not FirstAsync: EF Core can't wrap a MERGE in a SELECT, which FirstAsync would do.
        var values = await _dbContext.Database
            .SqlQuery<int>($"""
                MERGE [ClaimNumberSequences] WITH (HOLDLOCK) AS target
                USING (SELECT {organizationId} AS [OrganizationEntityId], {year} AS [Year]) AS source
                    ON target.[OrganizationEntityId] = source.[OrganizationEntityId] AND target.[Year] = source.[Year]
                WHEN MATCHED THEN
                    UPDATE SET [LastValue] = target.[LastValue] + 1
                WHEN NOT MATCHED THEN
                    INSERT ([OrganizationEntityId], [Year], [LastValue]) VALUES (source.[OrganizationEntityId], source.[Year], 1)
                OUTPUT inserted.[LastValue] AS [Value];
                """)
            .ToListAsync(cancellationToken);

        return ClaimNumber.Create(year, values.Single());
    }
}
