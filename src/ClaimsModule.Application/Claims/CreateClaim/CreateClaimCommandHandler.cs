using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Common.Results;
using ClaimsModule.Domain.ReferenceData;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Application.Claims.CreateClaim;

/// <summary>
/// Creates the claim in Draft with its loss event, parties, risk objects and optional initial reserve, and records the
/// intake issues, all in one transaction together with the claim number and the audit entries (spec 10.1; decisions.md T2).
/// </summary>
internal sealed class CreateClaimCommandHandler : ICommandHandler<CreateClaimCommand, ClaimCreatedDto>
{
    private readonly IReadDbContext _readDb;
    private readonly IClaimRepository _claims;
    private readonly IClaimNumberGenerator _claimNumbers;
    private readonly IReserveComponentRepository _reserveComponents;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ReserveAuthorityPolicy _authority;
    private readonly TimeProvider _timeProvider;

    /// <summary>The change reason of the initial reserve's transaction (decisions.md B22).</summary>
    public const string InitialReserveReason = "Initial reserve at FNOL intake.";

    public CreateClaimCommandHandler(
        IReadDbContext readDb,
        IClaimRepository claims,
        IClaimNumberGenerator claimNumbers,
        IReserveComponentRepository reserveComponents,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ReserveAuthorityPolicy authority,
        TimeProvider timeProvider)
    {
        _readDb = readDb;
        _claims = claims;
        _claimNumbers = claimNumbers;
        _reserveComponents = reserveComponents;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _authority = authority;
        _timeProvider = timeProvider;
    }

    public async Task<Result<ClaimCreatedDto>> Handle(CreateClaimCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var now = _timeProvider.GetUtcNow();

        // Read once, untracked: Claim.Create only copies its number and client name (spec 9.1, denormalised).
        Policy? policy = request.PolicyId is { } policyId
            ? await _readDb.Policies.FirstOrDefaultAsync(p => p.Id == policyId, cancellationToken)
            : null;

        Claim? claim = null;

        // The number must be taken inside the transaction, so a rollback leaves no gap (BR-C-04). On a transient
        // failure the whole block runs again on a clean change tracker (decisions.md A22).
        await _unitOfWork.ExecuteInTransactionAsync(
            async ct =>
            {
                var claimNumber = await _claimNumbers.NextAsync(now.Year, ct);
                claim = BuildClaim(request, claimNumber, policy, now);
                _claims.Add(claim);

                if (request.InitialReserve is { } initialReserve)
                {
                    _reserveComponents.Add(BuildInitialReserve(claim, initialReserve, now));
                }
            },
            cancellationToken);

        return new ClaimCreatedDto(claim!.Id, claim.ClaimNumber.Value);
    }

    /// <summary>
    /// The initial reserve is an Add on a new component, under the usual authority rules (decisions.md B22). The claim
    /// is new, so its approved total is zero.
    /// </summary>
    private ReserveComponent BuildInitialReserve(Claim claim, NewInitialReserve initialReserve, DateTimeOffset now)
    {
        var component = ReserveComponent.Create(claim.Id, initialReserve.Component!.Value);
        var submitted = component.Submit(
            claim,
            ReserveTransactionType.Add,
            new Money(initialReserve.Amount!.Value, component.Currency),
            InitialReserveReason,
            _currentUser.RequiredUserId(),
            approvedClaimTotal: 0m,
            _authority,
            now);

        // The validator checks the same rules first (amount, policy), so a failure here is a programming error.
        if (submitted.IsFailure)
        {
            throw new InvalidOperationException($"Validated initial reserve was rejected by the domain: {submitted.Error.Code}");
        }

        return component;
    }

    private static Claim BuildClaim(CreateClaimCommand request, ClaimNumber claimNumber, Policy? policy, DateTimeOffset now)
    {
        var claim = Claim.Create(
            claimNumber,
            policy,
            request.Severity ?? ClaimSeverity.Standard,
            now,
            request.LossDate!.Value,
            request.LossDescription!.Trim(),
            request.LossLocation,
            request.CauseOfLossCode!.Trim(),
            request.EstimatedLossAmount is { } amount ? Money.Usd(amount) : null,
            request.PoliceReportNumber);

        foreach (var party in request.Parties)
        {
            var added = claim.AddParty(
                party.Role,
                party.Type,
                party.FirstName,
                party.LastName,
                party.CompanyName,
                new ContactInfo(party.Email, party.Phone),
                party.Notes,
                now);

            // The validator checks the same rules first, so a failure here is a programming error.
            if (added.IsFailure)
            {
                throw new InvalidOperationException($"Validated party was rejected by the domain: {added.Error.Code}");
            }
        }

        foreach (var riskObject in request.RiskObjects)
        {
            claim.AddRiskObject(
                riskObject.AssetType,
                riskObject.AssetDescription!,
                riskObject.DamageDescription,
                riskObject.AssetReference,
                riskObject.IsPrimary);
        }

        // Spec 5.4: no claimant (Critical); no policy, loss date outside the policy period, no risk objects (Warnings).
        claim.RecordIntakeIssues(policy, now);
        return claim;
    }
}
