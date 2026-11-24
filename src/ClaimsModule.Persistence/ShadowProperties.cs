namespace ClaimsModule.Persistence;

/// <summary>
/// Names of the cross-cutting columns that every table carries as EF Core shadow properties
/// (spec 15.1; ARCHITECTURE.md, section 3; decisions.md A8). Domain classes don't see them.
/// </summary>
internal static class ShadowProperties
{
    /// <summary>The tenant column (spec "OrganisationId"; named as in the assessment, decisions.md P2).</summary>
    public const string OrganizationEntityId = nameof(OrganizationEntityId);

    public const string IsDeleted = nameof(IsDeleted);

    public const string DeletedAt = nameof(DeletedAt);

    public const string CreatedAt = nameof(CreatedAt);

    public const string UpdatedAt = nameof(UpdatedAt);

    public const string UserCreated = nameof(UserCreated);

    public const string UserModified = nameof(UserModified);

    /// <summary>ROWVERSION on the aggregate roots that need optimistic concurrency (Claims, ClaimReserveComponents).</summary>
    public const string RowVer = nameof(RowVer);
}
