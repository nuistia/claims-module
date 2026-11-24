using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.Configurations;

/// <summary>
/// CHECK constraints that mirror domain rules, so a bug or a manual SQL fix can't store an impossible row
/// (decisions.md T4). They are part of the model, so migrations add and drop them automatically.
/// </summary>
internal static class CheckConstraints
{
    /// <summary>Limits an enum column to the enum's names, matching the string conversion.</summary>
    public static TableBuilder<TEntity> HasEnumCheck<TEntity, TEnum>(this TableBuilder<TEntity> table, string column)
        where TEntity : class
        where TEnum : struct, Enum
    {
        string values = string.Join(", ", Enum.GetNames<TEnum>().Select(name => $"N'{name}'"));
        table.HasCheckConstraint($"CK_{table.Name}_{column}", $"[{column}] IN ({values})");
        return table;
    }

    /// <summary>A three-letter upper-case ISO 4217 code; the binary collation makes the check case-sensitive.</summary>
    public static TableBuilder<TEntity> HasCurrencyCheck<TEntity>(this TableBuilder<TEntity> table, string column)
        where TEntity : class
    {
        table.HasCheckConstraint(
            $"CK_{table.Name}_{column}",
            $"[{column}] COLLATE Latin1_General_BIN2 LIKE '[A-Z][A-Z][A-Z]'");
        return table;
    }
}
