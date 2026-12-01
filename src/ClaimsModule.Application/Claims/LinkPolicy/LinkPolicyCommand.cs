using ClaimsModule.Application.Messaging;

namespace ClaimsModule.Application.Claims.LinkPolicy;

/// <summary>Links a policy to a claim logged without one (BR-C-06, BR-C-02).</summary>
public sealed record LinkPolicyCommand(Guid ClaimId, Guid PolicyId) : ICommand;
