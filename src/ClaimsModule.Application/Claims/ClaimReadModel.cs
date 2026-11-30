using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Claims.ListClaims;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Reserves.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Application.Claims;

/// <summary>
/// Fields of the claim read models that come from other tables or from the clock. They are filled after the page
/// is read, with one small query each, instead of joins inside the AutoMapper projection.
/// </summary>
internal static class ClaimReadModel
{
    /// <summary>
    /// Total reserves of a claim: the current balance of every component except SubrogationRecoverable, which is
    /// an expected recovery, not money held for the loss (decisions.md A23).
    /// </summary>
    public static IQueryable<ReserveTotal> TotalReserves(IReadDbContext readDb, IReadOnlyCollection<Guid> claimIds) =>
        readDb.ReserveComponents
            .Where(r => claimIds.Contains(r.ClaimId) && r.ComponentType != ReserveComponentType.SubrogationRecoverable)
            .GroupBy(r => r.ClaimId)
            .Select(g => new ReserveTotal(g.Key, g.Sum(r => r.CurrentAmount)));

    public static async Task FillDerivedFieldsAsync(
        IReadDbContext readDb, IReadOnlyList<ClaimSummaryDto> items, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (items.Count == 0)
        {
            return;
        }

        var claimIds = items.Select(i => i.Id).ToList();
        var codes = items.Select(i => i.CauseOfLossCode).Distinct().ToList();
        var handlerIds = items.Where(i => i.AssignedHandlerId.HasValue).Select(i => i.AssignedHandlerId!.Value).Distinct().ToList();

        var totals = await TotalReserves(readDb, claimIds).ToDictionaryAsync(t => t.ClaimId, t => t.Amount, cancellationToken);

        // Names are looked up even for inactive codes, so old claims still show them.
        var causeNames = await readDb.CauseOfLossCodes
            .Where(c => codes.Contains(c.Code))
            .ToDictionaryAsync(c => c.Code, c => c.Name, cancellationToken);
        var handlerNames = await readDb.AppUsers
            .Where(u => handlerIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, cancellationToken);

        foreach (var item in items)
        {
            item.TotalReserves = totals.GetValueOrDefault(item.Id);
            item.CauseOfLossName = causeNames.GetValueOrDefault(item.CauseOfLossCode);
            item.AssignedHandlerName = item.AssignedHandlerId is { } id ? handlerNames.GetValueOrDefault(id) : null;
            item.IsSlaBreached = ClaimSla.IsBreached(item.Status, item.LastUpdatedAt, now);
        }
    }

    internal sealed record ReserveTotal(Guid ClaimId, decimal Amount);
}
