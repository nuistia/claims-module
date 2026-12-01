namespace ClaimsModule.Application.Common;

/// <summary>Helpers for partial-text search with SQL <c>LIKE</c>.</summary>
internal static class LikePattern
{
    public const string EscapeCharacter = "\\";

    /// <summary>Makes %, _ and [ in the user's text literal characters, not wildcards.</summary>
    public static string Escape(string value) =>
        value.Replace(EscapeCharacter, EscapeCharacter + EscapeCharacter, StringComparison.Ordinal)
            .Replace("%", EscapeCharacter + "%", StringComparison.Ordinal)
            .Replace("_", EscapeCharacter + "_", StringComparison.Ordinal)
            .Replace("[", EscapeCharacter + "[", StringComparison.Ordinal);
}
