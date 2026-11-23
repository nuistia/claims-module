using System.Globalization;

namespace ClaimsModule.Domain.Common;

/// <summary>
/// A monetary amount in one currency. All money is <c>DECIMAL(19,4)</c> in the database.
/// </summary>
/// <remarks>
/// The currency is always <see cref="DefaultCurrency"/> today. Carrying it anyway means multi-currency
/// would be a data change rather than a schema change.
/// </remarks>
public readonly record struct Money
{
    public const string DefaultCurrency = "USD";

    public Money(decimal amount, string currency)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(currency);
        if (currency.Length != 3 || !currency.All(char.IsAsciiLetterUpper))
        {
            throw new ArgumentException("Currency must be a three-letter upper-case ISO 4217 code.", nameof(currency));
        }

        Amount = decimal.Round(amount, 4, MidpointRounding.ToEven);
        Currency = currency;
    }

    public decimal Amount { get; }

    public string Currency { get; }

    public static Money Usd(decimal amount) => new(amount, DefaultCurrency);

    public static Money Zero(string currency) => new(0m, currency);

    public Money Add(Money other)
    {
        EnsureSameCurrency(other);
        return new Money(Amount + other.Amount, Currency);
    }

    public Money Subtract(Money other)
    {
        EnsureSameCurrency(other);
        return new Money(Amount - other.Amount, Currency);
    }

    public Money Negate() => new(-Amount, Currency);

    public Money Abs() => new(Math.Abs(Amount), Currency);

    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{Amount:0.00##} {Currency}");

    private void EnsureSameCurrency(Money other)
    {
        if (!string.Equals(Currency, other.Currency, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                string.Create(CultureInfo.InvariantCulture, $"Cannot combine {Currency} with {other.Currency}."));
        }
    }
}
