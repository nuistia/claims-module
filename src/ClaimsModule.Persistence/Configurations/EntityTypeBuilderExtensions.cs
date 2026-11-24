using ClaimsModule.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.Configurations;

internal static class EntityTypeBuilderExtensions
{
    /// <summary>
    /// Maps <see cref="Entity.Id"/> to the spec's key column (for example <c>ClaimId</c>; decisions.md D2).
    /// The domain assigns the id (<see cref="SequentialGuid"/>), so EF never generates it; the column keeps a
    /// <c>NEWSEQUENTIALID()</c> default for rows inserted by plain SQL (decisions.md D1).
    /// </summary>
    public static EntityTypeBuilder<TEntity> HasGuidKey<TEntity>(this EntityTypeBuilder<TEntity> builder, string columnName)
        where TEntity : Entity
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id)
            .HasColumnName(columnName)
            .HasDefaultValueSql(ColumnTypes.NewSequentialId)
            .ValueGeneratedNever();
        return builder;
    }

    /// <summary>Adds the <c>RowVer</c> ROWVERSION concurrency token (spec 15.1; decisions.md D4).</summary>
    public static EntityTypeBuilder<TEntity> HasRowVersion<TEntity>(this EntityTypeBuilder<TEntity> builder)
        where TEntity : class
    {
        builder.Property<byte[]>(ShadowProperties.RowVer).IsRowVersion().IsRequired();
        return builder;
    }

    /// <summary>Maps a currency code column as CHAR(3). Works for nullable and required columns.</summary>
    public static PropertyBuilder<TProperty> IsCurrencyCode<TProperty>(this PropertyBuilder<TProperty> property) =>
        property.HasMaxLength(ColumnTypes.CurrencyLength).IsFixedLength().IsUnicode(false);
}
