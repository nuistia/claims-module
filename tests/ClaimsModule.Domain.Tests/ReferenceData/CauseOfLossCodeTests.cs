using ClaimsModule.Domain.ReferenceData;
using ClaimsModule.Domain.ReferenceData.Enums;

namespace ClaimsModule.Domain.Tests.ReferenceData;

public class CauseOfLossCodeTests
{
    #region Create tests

    // Spec 5.6: the codes are seeded as active reference data. Spec 9.9 columns.
    [Fact]
    public void Create_SeedCode_IsActiveWithFields()
    {
        var code = CauseOfLossCode.Create(Guid.NewGuid(), "COL-FIRE", "Fire", PerilCategory.Property, "Structure or contents fire", 1);

        Assert.True(code.IsActive);
        Assert.Equal("COL-FIRE", code.Code);
        Assert.Equal("Fire", code.Name);
        Assert.Equal(PerilCategory.Property, code.PerilCategory);
        Assert.Equal("Structure or contents fire", code.Description);
        Assert.Equal(1, code.SortOrder);
    }

    // Spec 9.9: Code and Name are required.
    [Theory]
    [InlineData("", "Fire")]
    [InlineData("COL-FIRE", "  ")]
    public void Create_BlankCodeOrName_Throws(string code, string name)
    {
        Assert.ThrowsAny<ArgumentException>(() => CauseOfLossCode.Create(Guid.NewGuid(), code, name, PerilCategory.General, null, 1));
    }

    // Spec 5.6: the seven peril categories used by the seed codes.
    [Theory]
    [InlineData(PerilCategory.Property)]
    [InlineData(PerilCategory.Auto)]
    [InlineData(PerilCategory.Liability)]
    [InlineData(PerilCategory.Weather)]
    [InlineData(PerilCategory.Equipment)]
    [InlineData(PerilCategory.Crime)]
    [InlineData(PerilCategory.General)]
    public void Create_EachSpecPerilCategory_IsSupported(PerilCategory category)
    {
        Assert.Equal(category, CauseOfLossCode.Create(Guid.NewGuid(), "COL-X", "X", category, null, 1).PerilCategory);
    }

    #endregion
}
