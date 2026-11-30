using ClaimsModule.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace ClaimsModule.Persistence.Tests;

/// <summary>Checks the conventions from spec 15 against the EF Core model, table by table.</summary>
public sealed class ModelConventionTests
{
    private static readonly IModel Model = ModelFixture.DesignTimeModel();

    private static IEnumerable<IEntityType> DomainEntityTypes =>
        Model.GetEntityTypes().Where(e => typeof(Entity).IsAssignableFrom(e.ClrType));

    // Spec 9 and 15.3: the table names (ARCHITECTURE.md, section 3).
    [Fact]
    public void Model_HasEveryExpectedTable()
    {
        string[] expected =
        [
            "AppUsers", "CauseOfLossCodes", "ClaimAuditLog", "ClaimDocuments", "ClaimNumberSequences", "ClaimParties",
            "ClaimReserveComponents", "ClaimRiskObjects", "ClaimStatusTransitions", "ClaimValidationIssues", "Claims",
            "IdempotentRequests", "LossEvents", "Policies", "ReserveHistory",
        ];

        var tables = Model.GetEntityTypes().Select(e => e.GetTableName()).Order(StringComparer.Ordinal).ToArray();

        Assert.Equal(expected.Order(StringComparer.Ordinal), tables);
    }

    // Spec 15.1: UNIQUEIDENTIFIER keys defaulting to NEWSEQUENTIALID(); decisions.md D1: the domain assigns them.
    [Fact]
    public void DomainEntities_HaveSequentialGuidKeysAssignedByTheDomain()
    {
        foreach (var entityType in DomainEntityTypes)
        {
            var key = Assert.Single(entityType.FindPrimaryKey()!.Properties);

            Assert.Equal(typeof(Guid), key.ClrType);
            Assert.Equal("NEWSEQUENTIALID()", key.GetDefaultValueSql());
            Assert.Equal(ValueGenerated.Never, key.ValueGenerated);
        }
    }

    // Spec 15.1: tenant, soft delete and audit columns on every table (decisions.md A8).
    [Theory]
    [InlineData("OrganizationEntityId", typeof(Guid), false)]
    [InlineData("IsDeleted", typeof(bool), false)]
    [InlineData("DeletedAt", typeof(DateTimeOffset), true)]
    [InlineData("CreatedAt", typeof(DateTimeOffset), false)]
    [InlineData("UpdatedAt", typeof(DateTimeOffset), true)]
    [InlineData("UserCreated", typeof(Guid), true)]
    [InlineData("UserModified", typeof(Guid), true)]
    public void DomainEntities_HaveCrossCuttingColumn(string column, Type type, bool nullable)
    {
        foreach (var entityType in DomainEntityTypes)
        {
            var property = entityType.FindProperty(column);

            Assert.NotNull(property);
            Assert.Equal(type, Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType);
            Assert.Equal(nullable, property.IsNullable);
        }
    }

    // Spec 15.2 and ARCHITECTURE.md, section 3: soft delete and tenant isolation on every table.
    [Fact]
    public void DomainEntities_HaveSoftDeleteAndTenantFilter()
    {
        foreach (var entityType in DomainEntityTypes)
        {
            string filter = entityType.GetQueryFilter()!.ToString();

            Assert.Contains("IsDeleted", filter, StringComparison.Ordinal);
            Assert.Contains("OrganizationEntityId", filter, StringComparison.Ordinal);
        }
    }

    // Spec 15.1: ROWVERSION NOT NULL on the aggregate roots Claims and ClaimReserveComponents only.
    [Fact]
    public void RowVersion_IsOnClaimsAndReserveComponentsOnly()
    {
        var tablesWithRowVer = Model.GetEntityTypes()
            .Where(e => e.FindProperty("RowVer") is { IsConcurrencyToken: true, IsNullable: false })
            .Select(e => e.GetTableName())
            .Order(StringComparer.Ordinal);

        Assert.Equal(["ClaimReserveComponents", "Claims"], tablesWithRowVer);
    }

    // Spec 15.1: money is DECIMAL(19,4), never money or float.
    [Fact]
    public void DecimalColumns_AreDecimal19_4()
    {
        var decimals = Model.GetEntityTypes()
            .SelectMany(e => e.GetProperties())
            .Where(p => (Nullable.GetUnderlyingType(p.ClrType) ?? p.ClrType) == typeof(decimal))
            .ToList();

        Assert.NotEmpty(decimals);
        Assert.All(decimals, p => Assert.Equal("decimal(19,4)", p.GetColumnType()));
    }

    // Spec 15.1: timestamps are DATETIMEOFFSET(7).
    [Fact]
    public void TimestampColumns_AreDateTimeOffset7()
    {
        var timestamps = Model.GetEntityTypes()
            .SelectMany(e => e.GetProperties())
            .Where(p => (Nullable.GetUnderlyingType(p.ClrType) ?? p.ClrType) == typeof(DateTimeOffset));

        Assert.All(timestamps, p => Assert.Equal("datetimeoffset(7)", p.GetColumnType()));
    }

    // ARCHITECTURE.md, section 2.4: enums are stored by name in NVARCHAR columns, never as numbers.
    [Fact]
    public void EnumColumns_AreStoredAsStrings()
    {
        var enums = Model.GetEntityTypes()
            .SelectMany(e => e.GetProperties())
            .Where(p => (Nullable.GetUnderlyingType(p.ClrType) ?? p.ClrType).IsEnum)
            .ToList();

        Assert.NotEmpty(enums);
        Assert.All(enums, p => Assert.StartsWith("nvarchar(", p.GetColumnType(), StringComparison.Ordinal));
    }

    // Spec 9 and ARCHITECTURE.md, section 3: the unique keys the rules depend on.
    [Theory]
    [InlineData("Claims", "OrganizationEntityId,ClaimNumber")]
    [InlineData("ReserveHistory", "IdempotencyKey")]
    [InlineData("ReserveHistory", "ReserveComponentId,ChangeSequence")]
    [InlineData("ClaimReserveComponents", "ClaimId,ComponentType")]
    [InlineData("Policies", "OrganizationEntityId,PolicyNumber")]
    public void Table_HasUniqueIndex(string table, string properties)
    {
        var entityType = Model.GetEntityTypes().Single(e => e.GetTableName() == table);

        Assert.Contains(
            entityType.GetIndexes(),
            index => index.IsUnique && string.Join(",", index.Properties.Select(p => p.Name)) == properties);
    }

    // Decisions.md B26: one live row per key and user in an organisation; a released (soft-deleted) key can be used again.
    [Fact]
    public void IdempotentRequests_KeyIsUniquePerOrganizationAndUserAmongLiveRows()
    {
        var entityType = Model.GetEntityTypes().Single(e => e.GetTableName() == "IdempotentRequests");

        var index = Assert.Single(entityType.GetIndexes(), i => i.IsUnique);
        Assert.Equal(["OrganizationEntityId", "UserId", "IdempotencyKey"], index.Properties.Select(p => p.Name));
        Assert.Equal("[IsDeleted] = 0", index.GetFilter());
    }

    // Decisions.md T5: EF Core must know about the trigger so it doesn't use OUTPUT on the audit log.
    [Fact]
    public void AuditLog_DeclaresAppendOnlyTrigger()
    {
        var auditLog = Model.GetEntityTypes().Single(e => e.GetTableName() == "ClaimAuditLog");

        Assert.Contains(auditLog.GetDeclaredTriggers(), t => t.GetDatabaseName() == "TR_ClaimAuditLog_AppendOnly");
    }

    // The checked-in migrations match the model, so `dotnet ef migrations add` would find nothing new.
    [Fact]
    public void Migrations_AreUpToDateWithTheModel()
    {
        using var context = ModelFixture.CreateContext();

        Assert.False(context.Database.HasPendingModelChanges());
    }

    // Application queries read UpdatedAt by name (SLA rule, spec 12.2), so both layers must use the same column name.
    [Fact]
    public void AuditColumns_MatchTheShadowPropertyNames()
    {
        Assert.Equal(ShadowProperties.UpdatedAt, Application.Abstractions.Persistence.AuditColumns.UpdatedAt);
        Assert.NotNull(Model.FindEntityType(typeof(Domain.Claims.Claim))!.FindProperty(Application.Abstractions.Persistence.AuditColumns.UpdatedAt));
    }
}
