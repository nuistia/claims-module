namespace ClaimsModule.Domain.Reserves.Enums;

/// <summary>Who must approve a reserve transaction, decided by its absolute amount (spec 6.3).</summary>
public enum RequiredAuthority
{
    /// <summary>Up to $10,000: auto-approved.</summary>
    None,

    /// <summary>Above $10,000 up to $100,000: a Supervisor or Manager.</summary>
    Supervisor,

    /// <summary>Above $100,000: a Manager.</summary>
    Manager,
}
