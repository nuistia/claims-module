using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Claims.GetClaimDetail;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Application.Claims;

/// <summary>The user names of audit entries, which live in another table (spec 11.3 tab 5: "user").</summary>
internal static class AuditReadModel
{
    /// <summary>Looks up the names of the entries' users with one query; entries written by a job keep a null name.</summary>
    public static async Task FillUserNamesAsync(
        IReadDbContext readDb, IReadOnlyCollection<AuditEntryDto> items, CancellationToken cancellationToken)
    {
        var userIds = items.Select(i => i.CreatedByUserId).OfType<Guid>().Distinct().ToList();
        if (userIds.Count == 0)
        {
            return;
        }

        var names = await readDb.AppUsers
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, cancellationToken);

        foreach (var item in items)
        {
            item.CreatedByName = item.CreatedByUserId is { } userId ? names.GetValueOrDefault(userId) : null;
        }
    }
}
