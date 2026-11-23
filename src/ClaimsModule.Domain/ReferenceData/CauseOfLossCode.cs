using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.ReferenceData.Enums;

namespace ClaimsModule.Domain.ReferenceData;

/// <summary>
/// A cause of loss code such as <c>COL-FIRE</c> (spec 5.6, 9.9). Seeded reference data.
/// Loss events reference it by <see cref="Code"/>, not by id.
/// </summary>
public sealed class CauseOfLossCode : Entity
{
    private CauseOfLossCode()
    {
        // For EF Core.
    }

    private CauseOfLossCode(
        Guid id, string code, string name, PerilCategory perilCategory, string? description, int sortOrder)
        : base(id)
    {
        Code = code;
        Name = name;
        PerilCategory = perilCategory;
        Description = description;
        SortOrder = sortOrder;
        IsActive = true;
    }

    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public PerilCategory PerilCategory { get; private set; }

    /// <summary>The spec's "Notes" column, for example "Structure or contents fire".</summary>
    public string? Description { get; private set; }

    public bool IsActive { get; private set; }

    public int SortOrder { get; private set; }

    /// <summary>Creates an active code with a known id, for reference data seeding.</summary>
    public static CauseOfLossCode Create(
        Guid id, string code, string name, PerilCategory perilCategory, string? description, int sortOrder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        return new CauseOfLossCode(id, code, name, perilCategory, description, sortOrder);
    }
}
