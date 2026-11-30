using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common.Results;

namespace ClaimsModule.Application.Claims.AddParty;

internal sealed class AddClaimPartyCommandHandler : ICommandHandler<AddClaimPartyCommand, Guid>
{
    private readonly IClaimRepository _claims;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public AddClaimPartyCommandHandler(IClaimRepository claims, IUnitOfWork unitOfWork, TimeProvider timeProvider)
    {
        _claims = claims;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result<Guid>> Handle(AddClaimPartyCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var claim = await _claims.GetByIdAsync(request.ClaimId, cancellationToken);
        if (claim is null)
        {
            return ClaimErrors.NotFound(request.ClaimId);
        }

        var party = request.Party;
        var added = claim.AddParty(
            party.Role,
            party.Type,
            party.FirstName,
            party.LastName,
            party.CompanyName,
            new ContactInfo(party.Email, party.Phone),
            party.Notes,
            _timeProvider.GetUtcNow());
        if (added.IsFailure)
        {
            return added.Error;
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return added.Value.Id;
    }
}
