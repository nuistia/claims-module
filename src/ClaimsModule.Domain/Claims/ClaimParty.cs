using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Common.Results;

namespace ClaimsModule.Domain.Claims;

/// <summary>A person or company involved in a claim (spec 9.3). Part of the Claim aggregate.</summary>
public sealed class ClaimParty : Entity
{
    public const int NameMaxLength = 100;
    public const int CompanyNameMaxLength = 255;

    private ClaimParty()
    {
        // For EF Core.
    }

    private ClaimParty(
        Guid claimId,
        PartyRole partyRole,
        PartyType partyType,
        string? firstName,
        string? lastName,
        string? companyName,
        ContactInfo contact,
        string? notes)
    {
        ClaimId = claimId;
        PartyRole = partyRole;
        PartyType = partyType;
        FirstName = firstName;
        LastName = lastName;
        CompanyName = companyName;
        Contact = contact;
        Notes = notes;
        IsActive = true;
    }

    public Guid ClaimId { get; private set; }

    public PartyRole PartyRole { get; private set; }

    public PartyType PartyType { get; private set; }

    public string? FirstName { get; private set; }

    public string? LastName { get; private set; }

    public string? CompanyName { get; private set; }

    public ContactInfo Contact { get; private set; } = ContactInfo.None;

    public string? Notes { get; private set; }

    /// <summary>False once the party is removed from the claim. The row stays for the audit trail.</summary>
    public bool IsActive { get; private set; }

    public string DisplayName => PartyType == PartyType.Company ? CompanyName! : $"{FirstName} {LastName}";

    internal static Result<ClaimParty> Create(
        Guid claimId,
        PartyRole partyRole,
        PartyType partyType,
        string? firstName,
        string? lastName,
        string? companyName,
        ContactInfo contact,
        string? notes)
    {
        ArgumentNullException.ThrowIfNull(contact);

        if (partyType == PartyType.Person && (string.IsNullOrWhiteSpace(firstName) || string.IsNullOrWhiteSpace(lastName)))
        {
            return ClaimErrors.PersonNameRequired;
        }

        if (partyType == PartyType.Company && string.IsNullOrWhiteSpace(companyName))
        {
            return ClaimErrors.CompanyNameRequired;
        }

        return partyType == PartyType.Person
            ? new ClaimParty(claimId, partyRole, partyType, firstName!.Trim(), lastName!.Trim(), null, contact, notes)
            : new ClaimParty(claimId, partyRole, partyType, null, null, companyName!.Trim(), contact, notes);
    }

    internal void Deactivate() => IsActive = false;
}
