using System.Security.Claims;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Users.Enums;
using Microsoft.AspNetCore.Http;

namespace ClaimsModule.Infrastructure.Identity;

/// <summary>Reads the acting user and organisation from the validated JWT of the current request.</summary>
internal sealed class CurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUser(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public Guid? UserId => ReadGuid(ClaimsModuleClaimTypes.Subject);

    public UserRole? Role =>
        Enum.TryParse<UserRole>(_httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimsModuleClaimTypes.Role), out var role)
        && Enum.IsDefined(role)
            ? role
            : null;

    /// <remarks>
    /// Only tenant-filtered reads and new rows ask for it. Both happen after sign-in, so a missing claim is a
    /// programming error (an endpoint without <c>[Authorize]</c> touching tenant data) and throws.
    /// </remarks>
    public Guid OrganizationEntityId => ReadGuid(ClaimsModuleClaimTypes.Organization)
        ?? throw new InvalidOperationException("The current request has no organisation: it is not authenticated.");

    private Guid? ReadGuid(string claimType)
    {
        ClaimsPrincipal? principal = _httpContextAccessor.HttpContext?.User;
        string? value = principal?.FindFirstValue(claimType);
        return Guid.TryParse(value, out var id) ? id : null;
    }
}
