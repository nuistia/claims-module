using AutoMapper;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Claims;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common.Results;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Enums;

namespace ClaimsModule.Application.Reserves.AdjustReserve;

internal sealed class AdjustReserveCommandHandler : ICommandHandler<AdjustReserveCommand, ReserveSubmissionDto>
{
    private readonly IClaimRepository _claims;
    private readonly IReserveComponentRepository _reserveComponents;
    private readonly IReadDbContext _readDb;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ReserveAuthorityPolicy _authority;
    private readonly IMapper _mapper;
    private readonly TimeProvider _timeProvider;

    public AdjustReserveCommandHandler(
        IClaimRepository claims,
        IReserveComponentRepository reserveComponents,
        IReadDbContext readDb,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ReserveAuthorityPolicy authority,
        IMapper mapper,
        TimeProvider timeProvider)
    {
        _claims = claims;
        _reserveComponents = reserveComponents;
        _readDb = readDb;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _authority = authority;
        _mapper = mapper;
        _timeProvider = timeProvider;
    }

    public async Task<Result<ReserveSubmissionDto>> Handle(AdjustReserveCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var reserves = await ClaimReserveSet.LoadAsync(_claims, _reserveComponents, request.ClaimId, cancellationToken);
        if (reserves is null)
        {
            return ClaimErrors.NotFound(request.ClaimId);
        }

        var component = reserves.FindById(request.ReserveComponentId);
        if (component is null)
        {
            return ReserveErrors.ComponentNotFound;
        }

        var submitted = reserves.Submit(
            component,
            ReserveTransactionType.Adjust,
            request.Amount,
            request.ChangeReason,
            _currentUser.RequiredUserId(),
            _authority,
            _timeProvider.GetUtcNow());
        if (submitted.IsFailure)
        {
            return Result.Failure<ReserveSubmissionDto>(submitted.Errors);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var submission = submitted.Value;
        var transaction = await ReserveReadModel.ToDtoAsync(_mapper, _readDb, component, submission.Transaction, cancellationToken);
        return new ReserveSubmissionDto(transaction, submission.ExceedsClaimLimit ? [ReserveSubmission.ClaimLimitWarning] : []);
    }
}
