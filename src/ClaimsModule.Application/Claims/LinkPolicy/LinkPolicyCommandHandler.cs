using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common.Results;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Application.Claims.LinkPolicy;

internal sealed class LinkPolicyCommandHandler : ICommandHandler<LinkPolicyCommand>
{
    private readonly IReadDbContext _readDb;
    private readonly IClaimRepository _claims;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public LinkPolicyCommandHandler(
        IReadDbContext readDb, IClaimRepository claims, IUnitOfWork unitOfWork, TimeProvider timeProvider)
    {
        _readDb = readDb;
        _claims = claims;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result> Handle(LinkPolicyCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var claim = await _claims.GetByIdAsync(request.ClaimId, cancellationToken);
        if (claim is null)
        {
            return ClaimErrors.NotFound(request.ClaimId);
        }

        // Reference data, read untracked: the claim only copies its number and client name and checks the period.
        // The validator has already checked that the policy exists.
        var policy = await _readDb.Policies.FirstAsync(p => p.Id == request.PolicyId, cancellationToken);

        var linked = claim.LinkPolicy(policy, _timeProvider.GetUtcNow());
        if (linked.IsFailure)
        {
            return linked;
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
