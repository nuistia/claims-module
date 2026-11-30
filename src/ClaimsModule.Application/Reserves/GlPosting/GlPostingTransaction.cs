using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Domain.Reserves.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Application.Reserves.GlPosting;

/// <summary>What the GL posting commands read about a transaction. Null when the claim, id and key don't match.</summary>
internal sealed record GlPostingTransaction(ReserveComponentType ComponentType, decimal Amount, string Currency)
{
    public static Task<GlPostingTransaction?> FindAsync(
        IReadDbContext readDb, Guid claimId, Guid transactionId, string idempotencyKey, CancellationToken cancellationToken) =>
        readDb.ReserveComponents
            .Where(c => c.ClaimId == claimId)
            .SelectMany(c => c.Transactions, (c, t) => new { c.ComponentType, Transaction = t })
            .Where(x => x.Transaction.Id == transactionId && x.Transaction.IdempotencyKey == idempotencyKey)
            .Select(x => new GlPostingTransaction(x.ComponentType, x.Transaction.Amount, x.Transaction.Currency))
            .FirstOrDefaultAsync(cancellationToken);
}
