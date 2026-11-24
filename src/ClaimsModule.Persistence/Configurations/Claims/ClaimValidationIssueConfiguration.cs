using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.Configurations.Claims;

/// <summary>Stored validation findings (not in the spec's entity list; decisions.md D8).</summary>
internal sealed class ClaimValidationIssueConfiguration : IEntityTypeConfiguration<ClaimValidationIssue>
{
    public void Configure(EntityTypeBuilder<ClaimValidationIssue> builder)
    {
        builder.ToTable("ClaimValidationIssues", table =>
        {
            table.HasEnumCheck<ClaimValidationIssue, ValidationSeverity>(nameof(ClaimValidationIssue.Severity));
            table.HasEnumCheck<ClaimValidationIssue, ValidationIssueStatus>(nameof(ClaimValidationIssue.Status));

            // D8: a waiver always records why.
            table.HasCheckConstraint("CK_ClaimValidationIssues_WaiveReason", "[Status] <> N'Waived' OR [WaiveReason] IS NOT NULL");
        });

        builder.HasGuidKey("ClaimValidationIssueId");

        builder.Property(i => i.Code).HasMaxLength(ClaimValidationIssue.CodeMaxLength).IsRequired();
        builder.Property(i => i.Message).HasMaxLength(ClaimValidationIssue.MessageMaxLength).IsRequired();
        builder.Property(i => i.WaiveReason).HasMaxLength(ClaimValidationIssue.MessageMaxLength);

        builder.Ignore(i => i.IsOpen);
    }
}
