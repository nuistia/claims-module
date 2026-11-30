using AutoMapper;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Claims;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common.Results;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Users.Enums;

namespace ClaimsModule.Application.Reserves.ApproveReserve;

internal sealed class ApproveReserveCommandHandler : ICommandHandler<ApproveReserveCommand, ReserveTransactionDto>
{
    private readonly IClaimRepository _claims;
    private readonly IReserveComponentRepository _reserveComponents;
    private readonly IReadDbContext _readDb;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ReserveAuthorityPolicy _authority;
    private readonly IMapper _mapper;
    private readonly TimeProvider _timeProvider;

    public ApproveReserveCommandHandler(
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

    public async Task<Result<ReserveTransactionDto>> Handle(ApproveReserveCommand request, CancellationToken cancellationToken)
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

        // An unknown role has the least authority; every pending transaction needs more.
        var approved = component.Approve(
            reserves.Claim,
            request.TransactionId,
            _currentUser.RequiredUserId(),
            _currentUser.Role ?? UserRole.Handler,
            reserves.ApprovedClaimTotal,
            _authority,
            _timeProvider.GetUtcNow());
        if (approved.IsFailure)
        {
            return Result.Failure<ReserveTransactionDto>(approved.Errors);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return await ReserveReadModel.ToDtoAsync(_mapper, _readDb, component, approved.Value, cancellationToken);
    }
}
