namespace ClaimsModule.Infrastructure.Identity;

/// <summary>
/// The claims in our tokens (ARCHITECTURE.md, section 4.8). Short JWT names; the API turns off the default
/// mapping to long XML claim types, so the same names are read back.
/// </summary>
public static class ClaimsModuleClaimTypes
{
    public const string Subject = "sub";
    public const string Name = "name";
    public const string Role = "role";
    public const string Organization = "org";
}
