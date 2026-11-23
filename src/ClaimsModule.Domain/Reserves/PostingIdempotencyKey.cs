using System.Globalization;

namespace ClaimsModule.Domain.Reserves;

/// <summary>
/// The GL posting idempotency key <c>Reserve:{ReserveComponentId}:Change:{ChangeSequence}</c> (BR-R-06).
/// </summary>
public static class PostingIdempotencyKey
{
    public const int MaxLength = 200;

    public static string Create(Guid reserveComponentId, int changeSequence)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(changeSequence, 1);
        return string.Create(CultureInfo.InvariantCulture, $"Reserve:{reserveComponentId}:Change:{changeSequence}");
    }
}
