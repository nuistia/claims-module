using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common.Results;

namespace ClaimsModule.Application.Claims.RemoveParty;

internal sealed class RemoveClaimPartyCommandHandler : ICommandHandler<RemoveClaimPartyCommand>
{
    private readonly IClaimRepository _claims;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public RemoveClaimPartyCommandHandler(IClaimRepository claims, IUnitOfWork unitOfWork, TimeProvider timeProvider)
    {
        _claims = claims;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result> Handle(RemoveClaimPartyCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var claim = await _claims.GetByIdAsync(request.ClaimId, cancellationToken);
        if (claim is null)
        {
            return ClaimErrors.NotFound(request.ClaimId);
        }

        var removed = claim.RemoveParty(request.PartyId, _timeProvider.GetUtcNow());
        if (removed.IsFailure)
        {
            return removed;
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
