using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace ClaimsModule.Domain.Claims;

/// <summary>
/// A claim number in the format <c>CLM-{YYYY}-{0000000}</c>, for example <c>CLM-2026-0000142</c> (BR-C-04).
/// The sequence itself comes from the database counter (ARCHITECTURE.md, section 4.4).
/// </summary>
public readonly record struct ClaimNumber
{
    public const int MaxLength = 50;
    private const string Prefix = "CLM-";
    private const int MaxSequence = 9_999_999;

    private ClaimNumber(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static ClaimNumber Create(int year, int sequence)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(year, 2000);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(year, 9999);
        ArgumentOutOfRangeException.ThrowIfLessThan(sequence, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(sequence, MaxSequence);

        return new ClaimNumber(string.Create(CultureInfo.InvariantCulture, $"{Prefix}{year:D4}-{sequence:D7}"));
    }

    public static bool TryParse([NotNullWhen(true)] string? value, out ClaimNumber claimNumber)
    {
        claimNumber = default;

        // CLM-YYYY-NNNNNNN: 4 + 4 + 1 + 7 characters.
        if (value is null
            || value.Length != 16
            || !value.StartsWith(Prefix, StringComparison.Ordinal)
            || value[8] != '-'
            || !int.TryParse(value.AsSpan(4, 4), NumberStyles.None, CultureInfo.InvariantCulture, out int year)
            || !int.TryParse(value.AsSpan(9, 7), NumberStyles.None, CultureInfo.InvariantCulture, out int sequence)
            || year < 2000
            || sequence < 1)
        {
            return false;
        }

        claimNumber = new ClaimNumber(value);
        return true;
    }

    public static ClaimNumber Parse(string value) =>
        TryParse(value, out var claimNumber)
            ? claimNumber
            : throw new FormatException($"'{value}' is not a valid claim number.");

    public override string ToString() => Value;
}
