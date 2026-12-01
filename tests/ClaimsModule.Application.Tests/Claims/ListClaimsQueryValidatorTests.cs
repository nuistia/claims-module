using System.Globalization;
using ClaimsModule.Application.Claims.ListClaims;
using ClaimsModule.Application.Common;
using ClaimsModule.Domain.Claims.Enums;

namespace ClaimsModule.Application.Tests.Claims;

public class ListClaimsQueryValidatorTests
{
    private readonly ListClaimsQueryValidator _validator = new();

    #region Validate tests

    [Fact]
    public void Validate_Defaults_IsValid()
    {
        Assert.True(_validator.Validate(new ListClaimsQuery()).IsValid);
    }

    // Boundary values: page starts at 1; page size is 1..100.
    [Theory]
    [InlineData(0, 20, false)]
    [InlineData(1, 20, true)]
    [InlineData(1, 0, false)]
    [InlineData(1, 1, true)]
    [InlineData(1, PagingLimits.MaxPageSize, true)]
    [InlineData(1, PagingLimits.MaxPageSize + 1, false)]
    public void Validate_PageAndPageSize_Boundaries(int page, int pageSize, bool expectedValid)
    {
        var result = _validator.Validate(new ListClaimsQuery { Page = page, PageSize = pageSize });

        Assert.Equal(expectedValid, result.IsValid);
    }

    // The range may be a single day; an end before the start is rejected.
    [Theory]
    [InlineData("2025-06-01", "2025-06-01", true)]
    [InlineData("2025-06-01", "2025-06-02", true)]
    [InlineData("2025-06-02", "2025-06-01", false)]
    public void Validate_DateRange_EndNotBeforeStart(string from, string to, bool expectedValid)
    {
        var query = new ListClaimsQuery { DateFrom = DateOnly.Parse(from, CultureInfo.InvariantCulture), DateTo = DateOnly.Parse(to, CultureInfo.InvariantCulture) };

        Assert.Equal(expectedValid, _validator.Validate(query).IsValid);
    }

    [Fact]
    public void Validate_UndefinedStatus_IsInvalid()
    {
        var query = new ListClaimsQuery { Status = [ClaimStatus.Open, (ClaimStatus)99] };

        Assert.False(_validator.Validate(query).IsValid);
    }

    [Theory]
    [InlineData(ListClaimsQueryValidator.SearchMaxLength, true)]
    [InlineData(ListClaimsQueryValidator.SearchMaxLength + 1, false)]
    public void Validate_SearchLength_Boundary(int length, bool expectedValid)
    {
        var query = new ListClaimsQuery { Search = new string('a', length) };

        Assert.Equal(expectedValid, _validator.Validate(query).IsValid);
    }

    [Theory]
    [InlineData(ListClaimsQueryValidator.SearchMaxLength, true)]
    [InlineData(ListClaimsQueryValidator.SearchMaxLength + 1, false)]
    public void Validate_AssignedHandlerLength_Boundary(int length, bool expectedValid)
    {
        var query = new ListClaimsQuery { AssignedHandler = new string('a', length) };

        Assert.Equal(expectedValid, _validator.Validate(query).IsValid);
    }

    #endregion
}
