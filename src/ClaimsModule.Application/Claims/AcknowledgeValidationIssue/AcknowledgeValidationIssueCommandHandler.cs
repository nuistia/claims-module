using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common.Results;

namespace ClaimsModule.Application.Claims.AcknowledgeValidationIssue;

internal sealed class AcknowledgeValidationIssueCommandHandler : ICommandHandler<AcknowledgeValidationIssueCommand>
{
    private readonly IClaimRepository _claims;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _timeProvider;

    public AcknowledgeValidationIssueCommandHandler(
        IClaimRepository claims, IUnitOfWork unitOfWork, ICurrentUser currentUser, TimeProvider timeProvider)
    {
        _claims = claims;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _timeProvider = timeProvider;
    }

    public async Task<Result> Handle(AcknowledgeValidationIssueCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var claim = await _claims.GetByIdAsync(request.ClaimId, cancellationToken);
        if (claim is null)
        {
            return ClaimErrors.NotFound(request.ClaimId);
        }

        var acknowledged = claim.AcknowledgeValidationIssue(request.IssueId, _currentUser.RequiredUserId(), _timeProvider.GetUtcNow());
        if (acknowledged.IsFailure)
        {
            return acknowledged;
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
