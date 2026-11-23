namespace ClaimsModule.Domain.Claims;

/// <summary>A party's contact details. Mapped as an EF Core complex property (columns Email, Phone).</summary>
public sealed record ContactInfo
{
    public const int EmailMaxLength = 255;
    public const int PhoneMaxLength = 50;

    public ContactInfo(string? email, string? phone)
    {
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
    }

    public static ContactInfo None { get; } = new(null, null);

    public string? Email { get; }

    public string? Phone { get; }
}
