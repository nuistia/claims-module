using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.ClaimNumbers;

/// <summary>
/// The counter has a natural key and is only touched by <see cref="ClaimNumberGenerator"/>'s SQL, so it gets
/// none of the cross-cutting columns or filters (decisions.md D12).
/// </summary>
internal sealed class ClaimNumberSequenceConfiguration : IEntityTypeConfiguration<ClaimNumberSequence>
{
    public void Configure(EntityTypeBuilder<ClaimNumberSequence> builder)
    {
        builder.ToTable("ClaimNumberSequences", table =>
        {
            table.HasCheckConstraint("CK_ClaimNumberSequences_LastValue", "[LastValue] BETWEEN 0 AND 9999999");
            table.HasCheckConstraint("CK_ClaimNumberSequences_Year", "[Year] BETWEEN 2000 AND 9999");
        });

        builder.HasKey(s => new { s.OrganizationEntityId, s.Year });
        builder.Property(s => s.Year).ValueGeneratedNever();
    }
}
