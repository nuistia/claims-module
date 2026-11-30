using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Idempotency;
using ClaimsModule.Persistence.Idempotency.Enums;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimsModule.Persistence.Idempotency;

/// <summary>
/// Keeps <c>IdempotentRequests</c> rows (ARCHITECTURE.md, section 4.10; decisions.md B26).
/// </summary>
/// <remarks>
/// <para>
/// Every call uses its own DI scope, so its own <see cref="ClaimsDbContext"/>. The request's scoped context belongs
/// to the command: its Unit of Work may clear the change tracker on a retry (decisions.md A22), and a DbContext must
/// never be used by two operations at once. Each call is therefore one short transaction of its own.
/// </para>
/// <para>
/// <see cref="BeginAsync"/> reads first only to answer repeats cheaply. The read does not protect anything: two
/// requests can both read "no row" at the same moment (under RCSI readers don't block each other). The INSERT
/// against the unique index is the real guard; the loser gets error 2601 and reads the winner's row.
/// </para>
/// </remarks>
internal sealed class IdempotencyStore : IIdempotencyStore
{
    /// <summary>SQL Server: "Cannot insert duplicate key row in object with unique index".</summary>
    private const int UniqueIndexViolation = 2601;

    /// <summary>SQL Server: "Violation of UNIQUE KEY constraint".</summary>
    private const int UniqueConstraintViolation = 2627;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ICurrentUser _currentUser;

    public IdempotencyStore(IServiceScopeFactory scopeFactory, ICurrentUser currentUser)
    {
        _scopeFactory = scopeFactory;
        _currentUser = currentUser;
    }

    public async Task<IdempotencyStart> BeginAsync(string key, string requestHash, CancellationToken cancellationToken = default)
    {
        Guid userId = _currentUser.UserId
            ?? throw new InvalidOperationException("An Idempotency-Key needs a signed-in user.");

        await using var scope = _scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ClaimsDbContext>();

        var existing = await FindAsync(dbContext, userId, key, cancellationToken);
        if (existing is not null)
        {
            return Classify(existing, requestHash);
        }

        var record = new IdempotentRequest(userId, key, requestHash);
        dbContext.IdempotentRequests.Add(record);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return IdempotencyStart.Started(record.Id);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            // Another request with the same key inserted first, between our read and our insert.
            dbContext.ChangeTracker.Clear();
            var winner = await FindAsync(dbContext, userId, key, cancellationToken);

            // The winner may already have failed and released the key; the client can simply retry.
            return winner is null ? IdempotencyStart.InProgress : Classify(winner, requestHash);
        }
    }

    public async Task CompleteAsync(Guid recordId, StoredResponse response, CancellationToken cancellationToken = default)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ClaimsDbContext>();

        var record = await dbContext.IdempotentRequests.SingleAsync(r => r.Id == recordId, cancellationToken);
        record.Complete(response);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task ReleaseAsync(Guid recordId, CancellationToken cancellationToken = default)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ClaimsDbContext>();

        var record = await dbContext.IdempotentRequests.SingleOrDefaultAsync(r => r.Id == recordId, cancellationToken);
        if (record is null)
        {
            return;
        }

        // The interceptor turns this into a soft delete; the unique index ignores deleted rows.
        dbContext.IdempotentRequests.Remove(record);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static Task<IdempotentRequest?> FindAsync(
        ClaimsDbContext dbContext, Guid userId, string key, CancellationToken cancellationToken) =>
        dbContext.IdempotentRequests
            .AsNoTracking()
            .SingleOrDefaultAsync(r => r.UserId == userId && r.IdempotencyKey == key, cancellationToken);

    private static IdempotencyStart Classify(IdempotentRequest record, string requestHash)
    {
        if (!string.Equals(record.RequestHash, requestHash, StringComparison.Ordinal))
        {
            return IdempotencyStart.Mismatch;
        }

        return record.Status == IdempotentRequestStatus.Completed
            ? IdempotencyStart.Replay(record.ToStoredResponse())
            : IdempotencyStart.InProgress;
    }

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation };
}
