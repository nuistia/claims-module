using System.Linq.Expressions;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Documents;
using ClaimsModule.Domain.ReferenceData;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Users;
using ClaimsModule.Persistence.ClaimNumbers;
using ClaimsModule.Persistence.Idempotency;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence;

/// <summary>
/// The EF Core context for the whole module. Entity mapping lives in <c>Configurations/</c>; this class
/// adds what every table shares: the cross-cutting shadow columns and the soft-delete and tenant filters.
/// </summary>
public sealed class ClaimsDbContext : DbContext
{
    private readonly ICurrentUser _currentUser;

    public ClaimsDbContext(DbContextOptions<ClaimsDbContext> options, ICurrentUser currentUser)
        : base(options)
    {
        _currentUser = currentUser;
    }

    public DbSet<Claim> Claims => Set<Claim>();

    public DbSet<ReserveComponent> ReserveComponents => Set<ReserveComponent>();

    public DbSet<ReserveTransaction> ReserveTransactions => Set<ReserveTransaction>();

    public DbSet<ClaimDocument> ClaimDocuments => Set<ClaimDocument>();

    public DbSet<ClaimAuditLogEntry> ClaimAuditLog => Set<ClaimAuditLogEntry>();

    public DbSet<Policy> Policies => Set<Policy>();

    public DbSet<CauseOfLossCode> CauseOfLossCodes => Set<CauseOfLossCode>();

    public DbSet<AppUser> AppUsers => Set<AppUser>();

    public DbSet<ClaimStatusTransition> ClaimStatusTransitions => Set<ClaimStatusTransition>();

    internal DbSet<ClaimNumberSequence> ClaimNumberSequences => Set<ClaimNumberSequence>();

    internal DbSet<IdempotentRequest> IdempotentRequests => Set<IdempotentRequest>();

    /// <summary>
    /// Read by the global query filters. EF Core evaluates it per context instance, so each request
    /// sees only its own organisation's rows.
    /// </summary>
    internal Guid CurrentOrganizationEntityId => _currentUser.OrganizationEntityId;

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Spec 15.1: money is DECIMAL(19,4); timestamps are DATETIMEOFFSET(7).
        configurationBuilder.Properties<decimal>().HavePrecision(19, 4);
        configurationBuilder.Properties<DateTimeOffset>().HavePrecision(7);

        // Enums are stored as their names in NVARCHAR(50) short-code columns (ARCHITECTURE.md, section 2.4).
        foreach (var enumType in typeof(Entity).Assembly.GetTypes().Where(t => t.IsEnum))
        {
            configurationBuilder.Properties(enumType).HaveConversion<string>().HaveMaxLength(50);
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ClaimsDbContext).Assembly);

        foreach (var entityType in modelBuilder.Model.GetEntityTypes().Where(IsBusinessTable).ToList())
        {
            var entity = modelBuilder.Entity(entityType.ClrType);

            if (typeof(AggregateRoot).IsAssignableFrom(entityType.ClrType))
            {
                entity.Ignore(nameof(AggregateRoot.DomainEvents));
            }

            AddCrossCuttingColumns(entity);
            entity.HasQueryFilter(BuildSoftDeleteAndTenantFilter(entityType.ClrType));
        }
    }

    /// <summary>
    /// Every domain entity's table. This leaves out the claim-number counter, a storage detail (decisions.md D12),
    /// and types EF Core met by convention before a configuration mapped them as complex types (ContactInfo).
    /// </summary>
    private static bool IsBusinessTable(Microsoft.EntityFrameworkCore.Metadata.IMutableEntityType entityType) =>
        typeof(Entity).IsAssignableFrom(entityType.ClrType);

    private static void AddCrossCuttingColumns(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder entity)
    {
        entity.Property<Guid>(ShadowProperties.OrganizationEntityId).IsRequired();
        entity.Property<bool>(ShadowProperties.IsDeleted).HasDefaultValue(false);
        entity.Property<DateTimeOffset?>(ShadowProperties.DeletedAt);
        entity.Property<DateTimeOffset?>(ShadowProperties.UpdatedAt);
        entity.Property<Guid?>(ShadowProperties.UserCreated);
        entity.Property<Guid?>(ShadowProperties.UserModified);

        // ClaimAuditLogEntry has CreatedAt as a business property already (decisions.md D7).
        if (entity.Metadata.FindProperty(ShadowProperties.CreatedAt) is null)
        {
            entity.Property<DateTimeOffset>(ShadowProperties.CreatedAt).IsRequired();
        }
    }

    /// <summary>Builds <c>e =&gt; !e.IsDeleted &amp;&amp; e.OrganizationEntityId == CurrentOrganizationEntityId</c> for one entity type.</summary>
    private LambdaExpression BuildSoftDeleteAndTenantFilter(Type clrType)
    {
        var entity = Expression.Parameter(clrType, "e");

        var isDeleted = Expression.Call(
            typeof(EF), nameof(EF.Property), [typeof(bool)], entity, Expression.Constant(ShadowProperties.IsDeleted));
        var organizationId = Expression.Call(
            typeof(EF), nameof(EF.Property), [typeof(Guid)], entity, Expression.Constant(ShadowProperties.OrganizationEntityId));
        var currentOrganizationId = Expression.Property(Expression.Constant(this), nameof(CurrentOrganizationEntityId));

        var body = Expression.AndAlso(
            Expression.Not(isDeleted),
            Expression.Equal(organizationId, currentOrganizationId));

        return Expression.Lambda(body, entity);
    }
}
