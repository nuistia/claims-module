using System.Security.Claims;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Users.Enums;
using ClaimsModule.Infrastructure.BackgroundJobs;
using Microsoft.AspNetCore.Http;

namespace ClaimsModule.Infrastructure.Identity;

/// <summary>
/// Reads the acting user and organisation from the validated JWT of the current request. In a background job there is
/// no request: the user is null (system work) and the organisation is the job's (decisions.md B23).
/// </summary>
internal sealed class CurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly BackgroundJobScope _jobScope;

    public CurrentUser(IHttpContextAccessor httpContextAccessor, BackgroundJobScope jobScope)
    {
        _httpContextAccessor = httpContextAccessor;
        _jobScope = jobScope;
    }

    public Guid? UserId => ReadGuid(ClaimsModuleClaimTypes.Subject);

    public UserRole? Role =>
        Enum.TryParse<UserRole>(_httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimsModuleClaimTypes.Role), out var role)
        && Enum.IsDefined(role)
            ? role
            : null;

    /// <remarks>
    /// Only tenant-filtered reads and new rows ask for it. Both happen after sign-in or inside a background job that
    /// set its tenant, so a missing value is a programming error (an endpoint without <c>[Authorize]</c>, or a job that
    /// didn't enter its scope, touching tenant data) and throws.
    /// </remarks>
    public Guid OrganizationEntityId => ReadGuid(ClaimsModuleClaimTypes.Organization)
        ?? _jobScope.OrganizationEntityId
        ?? throw new InvalidOperationException("The current request has no organisation: it is not authenticated.");

    private Guid? ReadGuid(string claimType)
    {
        ClaimsPrincipal? principal = _httpContextAccessor.HttpContext?.User;
        string? value = principal?.FindFirstValue(claimType);
        return Guid.TryParse(value, out var id) ? id : null;
    }
}
