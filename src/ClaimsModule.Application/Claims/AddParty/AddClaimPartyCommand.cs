using ClaimsModule.Application.Claims.CreateClaim;
using ClaimsModule.Application.Messaging;

namespace ClaimsModule.Application.Claims.AddParty;

/// <summary>Adds a party to an existing claim (spec 10.1, 9.3). Returns the new party's id.</summary>
public sealed record AddClaimPartyCommand(Guid ClaimId, NewClaimParty Party) : ICommand<Guid>;
