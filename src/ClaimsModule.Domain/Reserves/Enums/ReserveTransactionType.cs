namespace ClaimsModule.Domain.Reserves.Enums;

public enum ReserveTransactionType
{
    /// <summary>A new reserve amount. Always greater than zero.</summary>
    Add,

    /// <summary>A change to the balance. May be negative while the balance stays at or above zero.</summary>
    Adjust,

    /// <summary>Takes the balance back to zero.</summary>
    Reverse,
}
