using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.Configurations.Claims;

/// <summary>Spec 9.3. People and companies involved in a claim.</summary>
internal sealed class ClaimPartyConfiguration : IEntityTypeConfiguration<ClaimParty>
{
    private const int PartyTypeLength = 20;

    public void Configure(EntityTypeBuilder<ClaimParty> builder)
    {
        builder.ToTable("ClaimParties", table =>
        {
            table.HasEnumCheck<ClaimParty, PartyRole>(nameof(ClaimParty.PartyRole));
            table.HasEnumCheck<ClaimParty, PartyType>(nameof(ClaimParty.PartyType));
            table.HasCheckConstraint(
                "CK_ClaimParties_Name",
                "([PartyType] = N'Person' AND [FirstName] IS NOT NULL AND [LastName] IS NOT NULL) OR ([PartyType] = N'Company' AND [CompanyName] IS NOT NULL)");
        });

        builder.HasGuidKey("ClaimPartyId");

        builder.Property(p => p.PartyType).HasMaxLength(PartyTypeLength);
        builder.Property(p => p.FirstName).HasMaxLength(ClaimParty.NameMaxLength);
        builder.Property(p => p.LastName).HasMaxLength(ClaimParty.NameMaxLength);
        builder.Property(p => p.CompanyName).HasMaxLength(ClaimParty.CompanyNameMaxLength);
        builder.Property(p => p.Notes);
        builder.Property(p => p.IsActive).HasDefaultValue(false);

        // ContactInfo is a value object stored in the party's own Email and Phone columns.
        builder.ComplexProperty(p => p.Contact, contact =>
        {
            contact.Property(c => c.Email).HasColumnName("Email").HasMaxLength(ContactInfo.EmailMaxLength);
            contact.Property(c => c.Phone).HasColumnName("Phone").HasMaxLength(ContactInfo.PhoneMaxLength);
        });

        builder.Ignore(p => p.DisplayName);
    }
}
