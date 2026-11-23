using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Domain.Tests.Claims;

public class ClaimNumberTests
{
    #region Create tests

    // Spec 5.3 example: CLM-2026-0000142.
    [Fact]
    public void Create_SpecExample_FormatsAsClmYearSevenDigits()
    {
        Assert.Equal("CLM-2026-0000142", ClaimNumber.Create(2026, 142).Value);
    }

    // BR-C-04 / spec 5.3: 7-digit zero-padded sequence. Boundaries 1 and 9,999,999, plus random valid values.
    [Theory]
    [InlineData(1, "CLM-2026-0000001")]
    [InlineData(2, "CLM-2026-0000002")]
    [InlineData(4_567, "CLM-2026-0004567")]
    [InlineData(1_000_000, "CLM-2026-1000000")]
    [InlineData(9_999_998, "CLM-2026-9999998")]
    [InlineData(9_999_999, "CLM-2026-9999999")]
    public void Create_SequenceWithinSevenDigits_IsZeroPadded(int sequence, string expected)
    {
        Assert.Equal(expected, ClaimNumber.Create(2026, sequence).Value);
    }

    // BR-C-04 / spec 5.3: the sequence starts at 1 and must fit in 7 digits. Boundaries 0 and 10,000,000, plus random invalid values.
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-250)]
    [InlineData(10_000_000)]
    [InlineData(12_345_678)]
    public void Create_SequenceOutsideSevenDigits_Throws(int sequence)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ClaimNumber.Create(2026, sequence));
    }

    // Spec 5.3: {YYYY} is a four-digit year. Our range is 2000-9999.
    [Theory]
    [InlineData(2000, "CLM-2000-0000001")]
    [InlineData(2026, "CLM-2026-0000001")]
    [InlineData(9999, "CLM-9999-0000001")]
    public void Create_FourDigitYear_IsUsed(int year, string expected)
    {
        Assert.Equal(expected, ClaimNumber.Create(year, 1).Value);
    }

    [Theory]
    [InlineData(1999)]
    [InlineData(10_000)]
    [InlineData(0)]
    public void Create_YearOutsideRange_Throws(int year)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ClaimNumber.Create(year, 1));
    }

    // BR-C-04: numbers are unique values, so the same year and sequence is the same number.
    [Fact]
    public void Create_SameYearAndSequence_AreEqual()
    {
        Assert.Equal(ClaimNumber.Create(2026, 142), ClaimNumber.Create(2026, 142));
        Assert.NotEqual(ClaimNumber.Create(2026, 142), ClaimNumber.Create(2025, 142));
    }

    #endregion

    #region TryParse tests

    [Theory]
    [InlineData("CLM-2026-0000142")]
    [InlineData("CLM-2000-0000001")]
    [InlineData("CLM-9999-9999999")]
    public void TryParse_ValidNumber_ReturnsTrueAndRoundTrips(string value)
    {
        Assert.True(ClaimNumber.TryParse(value, out var claimNumber));
        Assert.Equal(value, claimNumber.Value);
    }

    // Spec 5.3 format CLM-{YYYY}-{7 digits}: anything else is rejected.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("CLM-2026-142")]
    [InlineData("CLM-2026-00001420")]
    [InlineData("clm-2026-0000142")]
    [InlineData("CLM-26-0000142")]
    [InlineData("CLM_2026_0000142")]
    [InlineData(" CLM-2026-0000142")]
    [InlineData("CLM-2026-000014A")]
    [InlineData("CLM-2026-0000000")]
    [InlineData("CLM-1999-0000001")]
    public void TryParse_InvalidNumber_ReturnsFalse(string? value)
    {
        Assert.False(ClaimNumber.TryParse(value, out _));
    }

    #endregion

    #region Parse tests

    [Fact]
    public void Parse_ValidNumber_ReturnsClaimNumber()
    {
        Assert.Equal(ClaimNumber.Create(2026, 142), ClaimNumber.Parse("CLM-2026-0000142"));
    }

    [Fact]
    public void Parse_InvalidNumber_ThrowsFormatException()
    {
        Assert.Throws<FormatException>(() => ClaimNumber.Parse("CLM-2026-142"));
    }

    #endregion
}
