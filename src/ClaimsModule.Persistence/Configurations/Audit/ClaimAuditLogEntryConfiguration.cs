using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.Configurations.Audit;

/// <summary>Spec 9.8. The immutable audit log (BR-A-01).</summary>
internal sealed class ClaimAuditLogEntryConfiguration : IEntityTypeConfiguration<ClaimAuditLogEntry>
{
    /// <summary>Created in the InitialCreate migration; rejects every UPDATE and DELETE (decisions.md T5).</summary>
    public const string AppendOnlyTriggerName = "TR_ClaimAuditLog_AppendOnly";

    private const int EventTypeLength = 100;

    public void Configure(EntityTypeBuilder<ClaimAuditLogEntry> builder)
    {
        // Declaring the trigger stops EF Core from using OUTPUT clauses SQL Server doesn't allow on tables with triggers.
        builder.ToTable("ClaimAuditLog", table => table.HasTrigger(AppendOnlyTriggerName));

        builder.HasGuidKey("AuditLogId");

        builder.Property(a => a.EventType).HasMaxLength(EventTypeLength).IsRequired();
        builder.Property(a => a.Description).IsRequired();
        builder.Property(a => a.OldValue);
        builder.Property(a => a.NewValue);
        builder.Property(a => a.RelatedEntityType).HasMaxLength(ClaimAuditLogEntry.RelatedEntityTypeMaxLength);

        builder.HasOne<Claim>()
            .WithMany()
            .HasForeignKey(a => a.ClaimId)
            .OnDelete(DeleteBehavior.Restrict);

        // The audit tab and the SLA job's "already reported in the last 24 hours" check (ARCHITECTURE.md, section 4.6).
        builder.HasIndex(a => new { a.ClaimId, a.EventType, a.CreatedAt })
            .IsDescending(false, false, true);
    }
}
