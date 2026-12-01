using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Claims;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common.Results;
using ClaimsModule.Domain.Users.Enums;

namespace ClaimsModule.Application.Reserves.SetReserveLimitOverride;

internal sealed class SetReserveLimitOverrideCommandHandler : ICommandHandler<SetReserveLimitOverrideCommand>
{
    private readonly IClaimRepository _claims;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _timeProvider;

    public SetReserveLimitOverrideCommandHandler(
        IClaimRepository claims, IUnitOfWork unitOfWork, ICurrentUser currentUser, TimeProvider timeProvider)
    {
        _claims = claims;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _timeProvider = timeProvider;
    }

    public async Task<Result> Handle(SetReserveLimitOverrideCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var claim = await _claims.GetByIdAsync(request.ClaimId, cancellationToken);
        if (claim is null)
        {
            return ClaimErrors.NotFound(request.ClaimId);
        }

        var set = claim.SetReserveLimitOverride(
            _currentUser.RequiredUserId(), _currentUser.Role ?? UserRole.Handler, _timeProvider.GetUtcNow());
        if (set.IsFailure)
        {
            return set;
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
