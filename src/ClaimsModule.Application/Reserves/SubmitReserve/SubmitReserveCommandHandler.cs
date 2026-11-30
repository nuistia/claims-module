using AutoMapper;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Claims;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common.Results;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Enums;

namespace ClaimsModule.Application.Reserves.SubmitReserve;

internal sealed class SubmitReserveCommandHandler : ICommandHandler<SubmitReserveCommand, ReserveSubmissionDto>
{
    private readonly IClaimRepository _claims;
    private readonly IReserveComponentRepository _reserveComponents;
    private readonly IReadDbContext _readDb;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ReserveAuthorityPolicy _authority;
    private readonly IMapper _mapper;
    private readonly TimeProvider _timeProvider;

    public SubmitReserveCommandHandler(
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

    public async Task<Result<ReserveSubmissionDto>> Handle(SubmitReserveCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var reserves = await ClaimReserveSet.LoadAsync(_claims, _reserveComponents, request.ClaimId, cancellationToken);
        if (reserves is null)
        {
            return ClaimErrors.NotFound(request.ClaimId);
        }

        // The validator has already rejected a missing component type.
        var componentType = request.Component!.Value;
        var type = request.TransactionTypeOrDefault;

        var component = reserves.Find(componentType);
        var isNewComponent = component is null;
        if (component is null)
        {
            // Decision B22: only an Add opens a component.
            if (type != ReserveTransactionType.Add)
            {
                return ReserveErrors.ComponentNotOpened(componentType);
            }

            component = ReserveComponent.Create(request.ClaimId, componentType);
        }

        var submitted = reserves.Submit(
            component, type, request.Amount, request.ChangeReason, _currentUser.RequiredUserId(), _authority, _timeProvider.GetUtcNow());
        if (submitted.IsFailure)
        {
            return Result.Failure<ReserveSubmissionDto>(submitted.Errors);
        }

        if (isNewComponent)
        {
            _reserveComponents.Add(component);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var submission = submitted.Value;
        var transaction = await ReserveReadModel.ToDtoAsync(_mapper, _readDb, component, submission.Transaction, cancellationToken);
        return new ReserveSubmissionDto(transaction, submission.ExceedsClaimLimit ? [ReserveSubmission.ClaimLimitWarning] : []);
    }
}
