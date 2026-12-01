using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Identity;
using ClaimsModule.Domain.Users.Enums;

namespace ClaimsModule.Application.Tests.TestDoubles;

internal sealed class FakeUserDirectory : IUserDirectory
{
    public List<UserAccount> Users { get; } = [];

    public Task<UserAccount?> FindByUserNameAsync(string userName, CancellationToken cancellationToken = default) =>
        Task.FromResult(Users.FirstOrDefault(u => u.UserName == userName));

    public Task<UserAccount?> FindByIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Users.FirstOrDefault(u => u.Id == userId));
}

internal sealed class FakeTokenIssuer : IAccessTokenIssuer
{
    public static readonly DateTimeOffset ExpiresAt = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    public AccessToken Issue(UserAccount user) => new($"token-for-{user.UserName}", ExpiresAt);
}

internal sealed class FakeCurrentUser(Guid? userId, UserRole? role = UserRole.Handler) : ICurrentUser
{
    public Guid? UserId => userId;

    public UserRole? Role => role;

    public Guid OrganizationEntityId { get; } = Guid.NewGuid();
}
