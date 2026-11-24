using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Documents;
using ClaimsModule.Domain.Documents.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.Configurations.Documents;

/// <summary>Spec 9.7. Document metadata; the file itself lives in blob storage.</summary>
internal sealed class ClaimDocumentConfiguration : IEntityTypeConfiguration<ClaimDocument>
{
    private const int DocumentTypeLength = 100;

    public void Configure(EntityTypeBuilder<ClaimDocument> builder)
    {
        builder.ToTable("ClaimDocuments", table =>
        {
            table.HasEnumCheck<ClaimDocument, DocumentType>(nameof(ClaimDocument.DocumentType));
            table.HasCheckConstraint("CK_ClaimDocuments_FileSizeBytes", "[FileSizeBytes] > 0");
        });

        builder.HasGuidKey("ClaimDocumentId");

        builder.Property(d => d.DocumentType).HasMaxLength(DocumentTypeLength);
        builder.Property(d => d.DocumentName).HasMaxLength(ClaimDocument.DocumentNameMaxLength).IsRequired();
        builder.Property(d => d.BlobPath).HasMaxLength(ClaimDocument.BlobPathMaxLength).IsRequired();
        builder.Property(d => d.ContentType).HasMaxLength(ClaimDocument.ContentTypeMaxLength).IsRequired();
        builder.Property(d => d.Notes).HasMaxLength(ClaimDocument.NotesMaxLength);

        builder.HasOne<Claim>()
            .WithMany()
            .HasForeignKey(d => d.ClaimId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
