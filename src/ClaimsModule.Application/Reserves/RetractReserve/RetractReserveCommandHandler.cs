using AutoMapper;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Claims;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common.Results;
using ClaimsModule.Domain.Reserves;

namespace ClaimsModule.Application.Reserves.RetractReserve;

internal sealed class RetractReserveCommandHandler : ICommandHandler<RetractReserveCommand, ReserveTransactionDto>
{
    private readonly IClaimRepository _claims;
    private readonly IReserveComponentRepository _reserveComponents;
    private readonly IReadDbContext _readDb;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IMapper _mapper;
    private readonly TimeProvider _timeProvider;

    public RetractReserveCommandHandler(
        IClaimRepository claims,
        IReserveComponentRepository reserveComponents,
        IReadDbContext readDb,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IMapper mapper,
        TimeProvider timeProvider)
    {
        _claims = claims;
        _reserveComponents = reserveComponents;
        _readDb = readDb;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _mapper = mapper;
        _timeProvider = timeProvider;
    }

    public async Task<Result<ReserveTransactionDto>> Handle(RetractReserveCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var reserves = await ClaimReserveSet.LoadAsync(_claims, _reserveComponents, request.ClaimId, cancellationToken);
        if (reserves is null)
        {
            return ClaimErrors.NotFound(request.ClaimId);
        }

        var component = reserves.FindByTransaction(request.TransactionId);
        if (component is null)
        {
            return ReserveErrors.TransactionNotFound;
        }

        var retracted = component.Retract(reserves.Claim, request.TransactionId, _currentUser.RequiredUserId(), _timeProvider.GetUtcNow());
        if (retracted.IsFailure)
        {
            return Result.Failure<ReserveTransactionDto>(retracted.Errors);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return await ReserveReadModel.ToDtoAsync(_mapper, _readDb, component, retracted.Value, cancellationToken);
    }
}
