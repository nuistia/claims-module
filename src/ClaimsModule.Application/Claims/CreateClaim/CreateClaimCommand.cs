using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Reserves.Enums;

namespace ClaimsModule.Application.Claims.CreateClaim;

/// <summary>
/// FNOL intake (spec 5.2, 10.1): the claim, its loss event, parties, risk objects and optional initial reserve in one
/// request and one transaction. The three intake steps are a frontend concern; the API takes everything at once.
/// </summary>
public sealed record CreateClaimCommand : ICommand<ClaimCreatedDto>
{
    /// <summary>The policy to link, or null for "Unknown Policy" intake (BR-C-06).</summary>
    public Guid? PolicyId { get; init; }

    public DateTimeOffset? LossDate { get; init; }

    public string? LossDescription { get; init; }

    public string? CauseOfLossCode { get; init; }

    public string? LossLocation { get; init; }

    /// <summary>Optional first estimate in US dollars; never negative.</summary>
    public decimal? EstimatedLossAmount { get; init; }

    public string? PoliceReportNumber { get; init; }

    /// <summary>Optional; Standard when left out.</summary>
    public ClaimSeverity? Severity { get; init; }

    public IReadOnlyList<NewClaimParty> Parties { get; init; } = [];

    public IReadOnlyList<NewRiskObject> RiskObjects { get; init; } = [];

    /// <summary>Optional initial reserve (spec 5.2 step 3). Needs a linked policy (BR-C-06; decisions.md B8).</summary>
    public NewInitialReserve? InitialReserve { get; init; }
}

/// <summary>A party added at intake (spec 9.3).</summary>
public sealed record NewClaimParty
{
    public PartyRole Role { get; init; }

    public PartyType Type { get; init; }

    public string? FirstName { get; init; }

    public string? LastName { get; init; }

    public string? CompanyName { get; init; }

    public string? Email { get; init; }

    public string? Phone { get; init; }

    public string? Notes { get; init; }
}

/// <summary>A damaged asset added at intake (spec 9.4).</summary>
public sealed record NewRiskObject
{
    public AssetType AssetType { get; init; }

    public string? AssetDescription { get; init; }

    public string? DamageDescription { get; init; }

    public string? AssetReference { get; init; }

    public bool IsPrimary { get; init; }
}

/// <summary>
/// The initial reserve at intake: an Add transaction in US dollars, under the same authority rules as any other
/// (decisions.md B22). Above the auto-approval limit it waits for a Supervisor or Manager.
/// </summary>
public sealed record NewInitialReserve
{
    public ReserveComponentType? Component { get; init; }

    public decimal? Amount { get; init; }
}

/// <summary>The new claim's id and generated number (spec 5.2: shown in the success banner).</summary>
public sealed record ClaimCreatedDto(Guid Id, string ClaimNumber);
