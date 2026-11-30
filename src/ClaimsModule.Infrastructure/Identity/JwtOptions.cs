using System.ComponentModel.DataAnnotations;

namespace ClaimsModule.Infrastructure.Identity;

/// <summary>
/// The <c>Jwt</c> configuration section. Issuer and audience are in appsettings; the signing key comes from user
/// secrets locally and from the <c>Jwt__SigningKey</c> app setting in Azure (decisions.md Z9).
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required]
    public string Issuer { get; init; } = string.Empty;

    [Required]
    public string Audience { get; init; } = string.Empty;

    /// <summary>HMAC-SHA256 key; at least 32 characters (256 bits).</summary>
    [Required]
    [MinLength(32)]
    public string SigningKey { get; init; } = string.Empty;

    [Range(1, 24 * 60)]
    public int ExpiryMinutes { get; init; } = 480;
}
