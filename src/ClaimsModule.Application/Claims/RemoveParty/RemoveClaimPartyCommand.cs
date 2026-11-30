using ClaimsModule.Application.Messaging;

namespace ClaimsModule.Application.Claims.RemoveParty;

/// <summary>Soft-removes a party (IsActive = false). The last active Claimant can't be removed (spec 10.1).</summary>
public sealed record RemoveClaimPartyCommand(Guid ClaimId, Guid PartyId) : ICommand;
