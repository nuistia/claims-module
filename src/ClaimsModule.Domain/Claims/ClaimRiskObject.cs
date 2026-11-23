using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims;

/// <summary>An asset affected by the loss (spec 9.4). Part of the Claim aggregate.</summary>
public sealed class ClaimRiskObject : Entity
{
    public const int AssetDescriptionMaxLength = 500;
    public const int AssetReferenceMaxLength = 255;

    private ClaimRiskObject()
    {
        // For EF Core.
    }

    private ClaimRiskObject(
        Guid claimId,
        AssetType assetType,
        string assetDescription,
        string? damageDescription,
        string? assetReference,
        bool isPrimary)
    {
        ClaimId = claimId;
        AssetType = assetType;
        AssetDescription = assetDescription;
        DamageDescription = damageDescription;
        AssetReference = assetReference;
        IsPrimary = isPrimary;
    }

    public Guid ClaimId { get; private set; }

    public AssetType AssetType { get; private set; }

    public string AssetDescription { get; private set; } = null!;

    public string? DamageDescription { get; private set; }

    /// <summary>A VIN, property address, serial number and so on.</summary>
    public string? AssetReference { get; private set; }

    public bool IsPrimary { get; private set; }

    internal static ClaimRiskObject Create(
        Guid claimId,
        AssetType assetType,
        string assetDescription,
        string? damageDescription,
        string? assetReference,
        bool isPrimary)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(assetDescription);

        return new ClaimRiskObject(
            claimId,
            assetType,
            assetDescription.Trim(),
            string.IsNullOrWhiteSpace(damageDescription) ? null : damageDescription.Trim(),
            string.IsNullOrWhiteSpace(assetReference) ? null : assetReference.Trim(),
            isPrimary);
    }

    internal void SetPrimary(bool isPrimary) => IsPrimary = isPrimary;
}
