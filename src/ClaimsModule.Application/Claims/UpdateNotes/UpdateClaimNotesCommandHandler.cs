using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common.Results;

namespace ClaimsModule.Application.Claims.UpdateNotes;

internal sealed class UpdateClaimNotesCommandHandler : ICommandHandler<UpdateClaimNotesCommand>
{
    private readonly IClaimRepository _claims;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public UpdateClaimNotesCommandHandler(IClaimRepository claims, IUnitOfWork unitOfWork, TimeProvider timeProvider)
    {
        _claims = claims;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result> Handle(UpdateClaimNotesCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var claim = await _claims.GetByIdAsync(request.ClaimId, cancellationToken);
        if (claim is null)
        {
            return ClaimErrors.NotFound(request.ClaimId);
        }

        var updated = claim.UpdateNotes(request.Notes, _timeProvider.GetUtcNow());
        if (updated.IsFailure)
        {
            return updated;
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
