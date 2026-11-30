using AutoMapper;
using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Domain.Reserves;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Application.Reserves;

/// <summary>Fields of <see cref="ReserveTransactionDto"/> that come from other rows: the component type and user names.</summary>
internal static class ReserveReadModel
{
    /// <summary>The DTO of a transaction a command has just saved.</summary>
    public static async Task<ReserveTransactionDto> ToDtoAsync(
        IMapper mapper, IReadDbContext readDb, ReserveComponent component, ReserveTransaction transaction, CancellationToken cancellationToken)
    {
        var dto = mapper.Map<ReserveTransactionDto>(transaction);
        dto.ComponentType = component.ComponentType;
        await FillUserNamesAsync(readDb, [dto], cancellationToken);
        return dto;
    }

    /// <summary>Looks up the submitter, approver and rejecter names with one query.</summary>
    public static async Task FillUserNamesAsync(
        IReadDbContext readDb, IReadOnlyCollection<ReserveTransactionDto> items, CancellationToken cancellationToken)
    {
        var userIds = items
            .SelectMany(i => new[] { i.SubmittedByUserId, i.ApprovedByUserId, i.RejectedByUserId })
            .OfType<Guid>()
            .Distinct()
            .ToList();
        if (userIds.Count == 0)
        {
            return;
        }

        var names = await readDb.AppUsers
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, cancellationToken);

        foreach (var item in items)
        {
            item.SubmittedByName = names.GetValueOrDefault(item.SubmittedByUserId);
            item.ApprovedByName = item.ApprovedByUserId is { } approverId ? names.GetValueOrDefault(approverId) : null;
            item.RejectedByName = item.RejectedByUserId is { } rejecterId ? names.GetValueOrDefault(rejecterId) : null;
        }
    }
}
