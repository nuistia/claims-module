namespace ClaimsModule.Domain.Claims.Enums;

/// <summary>Party roles (BR-P-02). A claim may have several parties with the same role.</summary>
public enum PartyRole
{
    Claimant,
    Insured,
    ThirdParty,
    Witness,
    Attorney,
}
