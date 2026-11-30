using Microsoft.AspNetCore.Mvc.Filters;

namespace ClaimsModule.API.Idempotency;

/// <summary>
/// Marks a write endpoint that changes no state, such as signing in, so the <see cref="IdempotencyFilter"/> ignores
/// the <c>Idempotency-Key</c> header there.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = true)]
internal sealed class SkipIdempotencyAttribute : Attribute, IFilterMetadata
{
}
