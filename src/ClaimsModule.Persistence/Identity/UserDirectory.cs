using ClaimsModule.Application.Abstractions.Identity;
using ClaimsModule.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence.Identity;

internal sealed class UserDirectory : IUserDirectory
{
    private readonly ClaimsDbContext _dbContext;

    public UserDirectory(ClaimsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    /// <remarks>
    /// The global filter would read the caller's organisation, which a not-yet-signed-in caller doesn't have,
    /// so this one query skips the filters and applies the soft-delete part itself (decisions.md A17).
    /// </remarks>
    public Task<UserAccount?> FindByUserNameAsync(string userName, CancellationToken cancellationToken = default) =>
        ToAccounts(_dbContext.AppUsers
                .IgnoreQueryFilters()
                .Where(u => !EF.Property<bool>(u, ShadowProperties.IsDeleted) && u.UserName == userName))
            .FirstOrDefaultAsync(cancellationToken);

    public Task<UserAccount?> FindByIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        ToAccounts(_dbContext.AppUsers.Where(u => u.Id == userId))
            .FirstOrDefaultAsync(cancellationToken);

    private static IQueryable<UserAccount?> ToAccounts(IQueryable<AppUser> users) =>
        users.Select(u => new UserAccount(
            u.Id,
            u.UserName,
            u.DisplayName,
            u.Email,
            u.Role,
            u.IsActive,
            EF.Property<Guid>(u, ShadowProperties.OrganizationEntityId)));
}
