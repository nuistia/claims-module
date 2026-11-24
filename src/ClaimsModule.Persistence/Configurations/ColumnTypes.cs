namespace ClaimsModule.Persistence.Configurations;

/// <summary>Column sizes from spec 15.1 that several configurations share.</summary>
internal static class ColumnTypes
{
    /// <summary>Status codes, type codes, cause codes.</summary>
    public const int ShortCodeLength = 50;

    /// <summary>Display names, client names, file names.</summary>
    public const int NameLength = 255;

    /// <summary>ISO 4217 currency code, stored as CHAR(3).</summary>
    public const int CurrencyLength = 3;

    /// <summary>The default value of every GUID primary key, for rows inserted by plain SQL (decisions.md D1).</summary>
    public const string NewSequentialId = "NEWSEQUENTIALID()";
}
