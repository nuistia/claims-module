using System.Globalization;
using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Tests.Common;

public class MoneyTests
{
    private static decimal D(string value) => decimal.Parse(value, CultureInfo.InvariantCulture);

    #region Constructor tests

    // Spec 15.1: money is DECIMAL(19,4), so amounts keep 4 decimal places (banker's rounding at the 5th).
    [Theory]
    [InlineData("1.0000", "1.0000")]
    [InlineData("1.00004", "1.0000")]
    [InlineData("1.00005", "1.0000")]
    [InlineData("1.00006", "1.0001")]
    [InlineData("1.00015", "1.0002")]
    [InlineData("-8000.12345", "-8000.1234")]
    public void Constructor_Amount_IsRoundedToFourDecimals(string input, string expected)
    {
        Assert.Equal(D(expected), new Money(D(input), "USD").Amount);
    }

    // Decision D3: currency is a three-letter upper-case ISO code.
    [Theory]
    [InlineData("USD")]
    [InlineData("EUR")]
    [InlineData("MDL")]
    public void Constructor_ValidCurrency_IsKept(string currency)
    {
        Assert.Equal(currency, new Money(1m, currency).Currency);
    }

    [Theory]
    [InlineData("usd")]
    [InlineData("US")]
    [InlineData("USDT")]
    [InlineData("U5D")]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_InvalidCurrency_Throws(string currency)
    {
        Assert.ThrowsAny<ArgumentException>(() => new Money(1m, currency));
    }

    [Fact]
    public void Usd_UsesUsdCurrency()
    {
        Assert.Equal("USD", Money.Usd(10m).Currency);
        Assert.Equal(Money.DefaultCurrency, Money.Usd(10m).Currency);
    }

    #endregion

    #region Add tests

    // Spec 15.1: never float for money. Sums around the $10M reserve cap (BR-R-05) must be exact.
    [Theory]
    [InlineData("9999999.9999", "0.0001", "10000000.0000")]
    [InlineData("9999999.9999", "0.0002", "10000000.0001")]
    [InlineData("10000000", "1", "10000001")]
    [InlineData("25000", "5000", "30000")]
    public void Add_SameCurrency_IsExact(string left, string right, string expected)
    {
        Assert.Equal(D(expected), Money.Usd(D(left)).Add(Money.Usd(D(right))).Amount);
    }

    // Spec 6.2 example: Indemnity 25,000 + Expense 5,000 + SubrogationRecoverable -8,000.
    [Fact]
    public void Add_NegativeSubrogationAmount_ReducesTotal()
    {
        var total = Money.Usd(25_000m).Add(Money.Usd(5_000m)).Add(Money.Usd(-8_000m));

        Assert.Equal(22_000m, total.Amount);
    }

    [Fact]
    public void Add_DifferentCurrency_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => Money.Usd(1m).Add(new Money(1m, "EUR")));
    }

    #endregion

    #region Subtract tests

    [Fact]
    public void Subtract_SameCurrency_ReturnsDifference()
    {
        Assert.Equal(15_000m, Money.Usd(20_000m).Subtract(Money.Usd(5_000m)).Amount);
    }

    [Fact]
    public void Subtract_DifferentCurrency_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => Money.Usd(1m).Subtract(new Money(1m, "EUR")));
    }

    #endregion

    #region Negate and Abs tests

    // Decision B5: authority is checked on the absolute amount of a decrease.
    [Theory]
    [InlineData("-150000", "150000")]
    [InlineData("-0.0001", "0.0001")]
    [InlineData("8000", "8000")]
    [InlineData("0", "0")]
    public void Abs_ReturnsAbsoluteAmount(string amount, string expected)
    {
        Assert.Equal(D(expected), Money.Usd(D(amount)).Abs().Amount);
    }

    [Fact]
    public void Negate_FlipsSign()
    {
        Assert.Equal(-5_000m, Money.Usd(5_000m).Negate().Amount);
    }

    #endregion
}
