using ClaimsModule.Application.Messaging;

namespace ClaimsModule.Application.Reserves.SetReserveLimitOverride;

/// <summary>
/// A Manager allows the claim's reserves to total more than $10M (BR-R-05), so pending transactions above the cap can
/// be approved. Setting it again changes nothing.
/// </summary>
public sealed record SetReserveLimitOverrideCommand(Guid ClaimId) : ICommand;
