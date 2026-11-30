using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Common.Results;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Enums;

namespace ClaimsModule.Application.Reserves;

/// <summary>
/// A claim and all its reserve components, loaded for tracking by a reserve command. The reserve methods need the
/// claim (lock, policy, override flag) and the claim's approved total across components (decisions.md B17).
/// </summary>
internal sealed class ClaimReserveSet
{
    private ClaimReserveSet(Claim claim, IReadOnlyList<ReserveComponent> components)
    {
        Claim = claim;
        Components = components;
    }

    public Claim Claim { get; }

    public IReadOnlyList<ReserveComponent> Components { get; }

    /// <summary>The balances of Indemnity, Expense and ALAE (BR-R-05; decisions.md B6).</summary>
    public decimal ApprovedClaimTotal => Components
        .Where(c => ReserveAuthorityPolicy.CountsTowardsClaimTotal(c.ComponentType))
        .Sum(c => c.CurrentAmount);

    /// <summary>Loads the claim and its components, or returns null when the claim doesn't exist.</summary>
    public static async Task<ClaimReserveSet?> LoadAsync(
        IClaimRepository claims, IReserveComponentRepository reserveComponents, Guid claimId, CancellationToken cancellationToken)
    {
        var claim = await claims.GetByIdAsync(claimId, cancellationToken);
        if (claim is null)
        {
            return null;
        }

        var components = await reserveComponents.ListByClaimAsync(claimId, cancellationToken);
        return new ClaimReserveSet(claim, components);
    }

    public ReserveComponent? Find(ReserveComponentType componentType) =>
        Components.FirstOrDefault(c => c.ComponentType == componentType);

    public ReserveComponent? FindById(Guid reserveComponentId) =>
        Components.FirstOrDefault(c => c.Id == reserveComponentId);

    public ReserveComponent? FindByTransaction(Guid transactionId) =>
        Components.FirstOrDefault(c => c.Transactions.Any(t => t.Id == transactionId));

    /// <summary>
    /// Submits an Add, Adjust or Reverse on <paramref name="component"/>. A reversal takes no amount: it is minus the
    /// balance (decisions.md B20). The validators have already checked that the other types have one.
    /// </summary>
    public Result<ReserveSubmission> Submit(
        ReserveComponent component,
        ReserveTransactionType type,
        decimal? amount,
        string? changeReason,
        Guid userId,
        ReserveAuthorityPolicy policy,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(component);

        return type == ReserveTransactionType.Reverse
            ? component.SubmitReversal(Claim, changeReason, userId, ApprovedClaimTotal, policy, now)
            : component.Submit(
                Claim, type, new Money(amount!.Value, component.Currency), changeReason, userId, ApprovedClaimTotal, policy, now);
    }
}
