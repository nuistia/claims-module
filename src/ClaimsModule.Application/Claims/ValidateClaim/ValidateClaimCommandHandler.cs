using AutoMapper;
using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Claims.GetClaimDetail;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common.Results;
using ClaimsModule.Domain.ReferenceData;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Application.Claims.ValidateClaim;

internal sealed class ValidateClaimCommandHandler : ICommandHandler<ValidateClaimCommand, IReadOnlyList<ValidationIssueDto>>
{
    private readonly IReadDbContext _readDb;
    private readonly IClaimRepository _claims;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly TimeProvider _timeProvider;

    public ValidateClaimCommandHandler(
        IReadDbContext readDb, IClaimRepository claims, IUnitOfWork unitOfWork, IMapper mapper, TimeProvider timeProvider)
    {
        _readDb = readDb;
        _claims = claims;
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _timeProvider = timeProvider;
    }

    public async Task<Result<IReadOnlyList<ValidationIssueDto>>> Handle(ValidateClaimCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var claim = await _claims.GetByIdAsync(request.ClaimId, cancellationToken);
        if (claim is null)
        {
            return ClaimErrors.NotFound(request.ClaimId);
        }

        Policy? policy = claim.PolicyId is { } policyId
            ? await _readDb.Policies.FirstOrDefaultAsync(p => p.Id == policyId, cancellationToken)
            : null;

        var revalidated = claim.RevalidateIntakeIssues(policy, _timeProvider.GetUtcNow());
        if (revalidated.IsFailure)
        {
            return Result.Failure<IReadOnlyList<ValidationIssueDto>>(revalidated.Errors);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // Same order as the claim detail.
        return claim.ValidationIssues
            .OrderBy(i => i.RaisedAt)
            .ThenBy(i => i.Id)
            .Select(i => _mapper.Map<ValidationIssueDto>(i))
            .ToList();
    }
}
