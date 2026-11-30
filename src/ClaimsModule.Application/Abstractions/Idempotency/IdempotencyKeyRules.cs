namespace ClaimsModule.Application.Abstractions.Idempotency;

/// <summary>Limits shared by the API's header check and the <c>IdempotentRequests</c> column (decisions.md B26).</summary>
public static class IdempotencyKeyRules
{
    /// <summary>The longest key a client may send. A UUID (36 characters) fits easily.</summary>
    public const int MaxLength = 200;
}
