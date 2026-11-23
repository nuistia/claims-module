namespace ClaimsModule.Domain.Reserves.Enums;

/// <summary>Reserve component types (spec 6.2). Only SubrogationRecoverable may go negative.</summary>
public enum ReserveComponentType
{
    Indemnity,
    Expense,

    /// <summary>Allocated Loss Adjustment Expense: attorney and court costs.</summary>
    ALAE,

    SubrogationRecoverable,
}
