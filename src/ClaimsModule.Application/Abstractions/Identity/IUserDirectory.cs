namespace ClaimsModule.Application.Abstractions.Identity;

/// <summary>Finds the seeded mock users for sign-in (ARCHITECTURE.md, section 4.8).</summary>
public interface IUserDirectory
{
    /// <summary>
    /// Finds a user by user name in any organisation. Sign-in happens before the caller has a token, so there is
    /// no organisation to filter by yet; soft-deleted users are still left out.
    /// </summary>
    Task<UserAccount?> FindByUserNameAsync(string userName, CancellationToken cancellationToken = default);

    /// <summary>Finds a user of the current organisation by id.</summary>
    Task<UserAccount?> FindByIdAsync(Guid userId, CancellationToken cancellationToken = default);
}
