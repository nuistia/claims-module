using ClaimsModule.Application.Abstractions.Idempotency;
using Microsoft.Extensions.Primitives;

namespace ClaimsModule.API.Idempotency;

/// <summary>The <c>Idempotency-Key</c> header's name and format (decisions.md B26).</summary>
internal static class IdempotencyKey
{
    public const string HeaderName = "Idempotency-Key";

    /// <summary>Added to a response that is a stored copy of an earlier one.</summary>
    public const string ReplayedHeaderName = "Idempotent-Replayed";

    public const int MaxLength = IdempotencyKeyRules.MaxLength;

    /// <summary>Lowest and highest printable ASCII characters (no spaces or control characters).</summary>
    private const char FirstAllowed = '!';
    private const char LastAllowed = '~';

    /// <summary>
    /// A key is one header value of 1 to <see cref="MaxLength"/> printable ASCII characters. A UUID is the usual choice.
    /// </summary>
    public static bool TryRead(StringValues headerValues, out string key)
    {
        key = string.Empty;
        if (headerValues.Count != 1 || headerValues[0] is not { Length: > 0 and <= MaxLength } value)
        {
            return false;
        }

        if (!value.All(c => c is >= FirstAllowed and <= LastAllowed))
        {
            return false;
        }

        key = value;
        return true;
    }
}
