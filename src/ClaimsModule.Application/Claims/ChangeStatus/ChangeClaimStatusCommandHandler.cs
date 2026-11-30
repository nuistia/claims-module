using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Common.Results;
using ClaimsModule.Domain.Reserves.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Application.Claims.ChangeStatus;

internal sealed class ChangeClaimStatusCommandHandler : ICommandHandler<ChangeClaimStatusCommand>
{
    private readonly IReadDbContext _readDb;
    private readonly IClaimRepository _claims;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _timeProvider;

    public ChangeClaimStatusCommandHandler(
        IReadDbContext readDb, IClaimRepository claims, IUnitOfWork unitOfWork, ICurrentUser currentUser, TimeProvider timeProvider)
    {
        _readDb = readDb;
        _claims = claims;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _timeProvider = timeProvider;
    }

    public async Task<Result> Handle(ChangeClaimStatusCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        // The validator has already rejected a missing target status.
        var targetStatus = request.TargetStatus!.Value;

        var claim = await _claims.GetByIdAsync(request.ClaimId, cancellationToken);
        if (claim is null)
        {
            return ClaimErrors.NotFound(request.ClaimId);
        }

        // The allowed moves and the role each needs come from the ClaimStatusTransitions table (decisions.md A9, B7).
        var transitions = await _readDb.ClaimStatusTransitions
            .Where(t => t.FromStatus == claim.Status)
            .Select(t => new { t.ToStatus, t.RequiredRole })
            .ToListAsync(cancellationToken);

        var transition = transitions.Find(t => t.ToStatus == targetStatus);
        if (transition is null)
        {
            var validNextStatuses = transitions.Select(t => t.ToStatus).Order().ToList();
            return ClaimErrors.TransitionNotAllowed(claim.Status, targetStatus, validNextStatuses);
        }

        // Roles are ordered Handler < Supervisor < Manager, and a higher role inherits the lower ones.
        if (_currentUser.Role is not { } role || role < transition.RequiredRole)
        {
            return ClaimErrors.TransitionRoleNotAllowed;
        }

        var reserves = await ReadReservesAsync(claim.Id, targetStatus, cancellationToken);

        var changed = claim.ChangeStatus(
            targetStatus,
            request.Reason,
            request.ConfirmOpenReserves,
            reserves,
            _currentUser.RequiredUserId(),
            _timeProvider.GetUtcNow());
        if (changed.IsFailure)
        {
            return changed;
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    /// <summary>Reads the reserve facts only for the moves whose conditions need them (PendingPayment, Closed).</summary>
    private async Task<ClaimReserveSummary> ReadReservesAsync(Guid claimId, ClaimStatus targetStatus, CancellationToken cancellationToken)
    {
        if (targetStatus is not (ClaimStatus.PendingPayment or ClaimStatus.Closed))
        {
            return ClaimReserveSummary.None;
        }

        var components = _readDb.ReserveComponents.Where(r => r.ClaimId == claimId);
        var transactions = components.SelectMany(r => r.Transactions);

        return new ClaimReserveSummary(
            HasPendingTransactions: await transactions.AnyAsync(t => t.ApprovalStatus == ApprovalStatus.PendingApproval, cancellationToken),
            HasApprovedTransaction: await transactions.AnyAsync(
                t => t.ApprovalStatus == ApprovalStatus.Approved || t.ApprovalStatus == ApprovalStatus.AutoApproved, cancellationToken),
            HasOpenBalance: await components.AnyAsync(r => r.CurrentAmount > 0m, cancellationToken));
    }
}
