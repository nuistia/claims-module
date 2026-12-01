using ClaimsModule.Persistence.Configurations;
using ClaimsModule.Persistence.Idempotency.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.Idempotency;

/// <summary>The <c>IdempotentRequests</c> table (ARCHITECTURE.md, section 4.10; decisions.md B26).</summary>
internal sealed class IdempotentRequestConfiguration : IEntityTypeConfiguration<IdempotentRequest>
{
    public void Configure(EntityTypeBuilder<IdempotentRequest> builder)
    {
        builder.ToTable("IdempotentRequests", table =>
        {
            table.HasEnumCheck<IdempotentRequest, IdempotentRequestStatus>(nameof(IdempotentRequest.Status));
            table.HasCheckConstraint(
                "CK_IdempotentRequests_CompletedHasResponse",
                "[Status] <> N'Completed' OR [ResponseStatusCode] IS NOT NULL");
        });

        builder.HasGuidKey("IdempotentRequestId");

        // Keys are printable ASCII (decisions.md B26), so VARCHAR is enough.
        builder.Property(r => r.IdempotencyKey).HasMaxLength(IdempotentRequest.KeyMaxLength).IsUnicode(false).IsRequired();
        builder.Property(r => r.RequestHash)
            .HasMaxLength(IdempotentRequest.RequestHashLength).IsFixedLength().IsUnicode(false).IsRequired();

        // Persistence enums are not covered by the Domain enum convention in ClaimsDbContext, so convert this one here.
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(ColumnTypes.ShortCodeLength);

        builder.Property(r => r.ResponseContentType).HasMaxLength(IdempotentRequest.ContentTypeMaxLength);
        builder.Property(r => r.ResponseLocation).HasMaxLength(IdempotentRequest.LocationMaxLength);
        builder.Property(r => r.ResponseBody);

        // The guard against concurrent duplicates: of two requests that both read "no row", only one can insert.
        // Released keys are soft-deleted, and the filter leaves them out, so the key can be used again.
        builder.Property<Guid>(ShadowProperties.OrganizationEntityId);
        builder.Property<bool>(ShadowProperties.IsDeleted);
        builder.HasIndex(ShadowProperties.OrganizationEntityId, nameof(IdempotentRequest.UserId), nameof(IdempotentRequest.IdempotencyKey))
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");
    }
}
