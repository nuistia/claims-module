namespace ClaimsModule.Application.Abstractions.Persistence;

/// <summary>
/// Names of the cross-cutting columns that queries read with <c>EF.Property</c>. They are shadow properties, so
/// the domain classes don't have them (decisions.md A8). Persistence uses the same names (checked by a test).
/// </summary>
public static class AuditColumns
{
    /// <summary>Last change to the row; the SLA rule measures from it (spec 12.2).</summary>
    public const string UpdatedAt = nameof(UpdatedAt);
}
