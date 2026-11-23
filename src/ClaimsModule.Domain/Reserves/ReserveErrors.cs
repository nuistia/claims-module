using ClaimsModule.Domain.Common.Results;

namespace ClaimsModule.Domain.Reserves;

/// <summary>Expected failures of the ReserveComponent aggregate. The codes are stable; clients and tests may rely on them.</summary>
public static class ReserveErrors
{
    public static Error CurrencyMismatch(string reserveCurrency) => Error.Validation(
        "Reserve.CurrencyMismatch", $"This reserve is held in {reserveCurrency}.");
}
