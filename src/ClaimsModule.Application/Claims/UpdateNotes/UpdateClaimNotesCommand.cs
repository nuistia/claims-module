using ClaimsModule.Application.Messaging;

namespace ClaimsModule.Application.Claims.UpdateNotes;

/// <summary>Replaces the claim notes (spec 11.3, Overview tab). Blank text clears them.</summary>
public sealed record UpdateClaimNotesCommand(Guid ClaimId, string? Notes) : ICommand;
