using ClaimsModule.Domain.Users;
using ClaimsModule.Domain.Users.Enums;

namespace ClaimsModule.Domain.Tests.Users;

public class AppUserTests
{
    #region HasRole tests

    // Decision D9: Manager ⊇ Supervisor ⊇ Handler. Spec 6.3: "Supervisor or Manager" approves up to $100k,
    // BR-ST-04: Supervisor reopens (a Manager may too). Full 3 x 3 matrix.
    [Theory]
    [InlineData(UserRole.Handler, UserRole.Handler, true)]
    [InlineData(UserRole.Handler, UserRole.Supervisor, false)]
    [InlineData(UserRole.Handler, UserRole.Manager, false)]
    [InlineData(UserRole.Supervisor, UserRole.Handler, true)]
    [InlineData(UserRole.Supervisor, UserRole.Supervisor, true)]
    [InlineData(UserRole.Supervisor, UserRole.Manager, false)]
    [InlineData(UserRole.Manager, UserRole.Handler, true)]
    [InlineData(UserRole.Manager, UserRole.Supervisor, true)]
    [InlineData(UserRole.Manager, UserRole.Manager, true)]
    public void HasRole_FollowsRoleHierarchy(UserRole userRole, UserRole required, bool expected)
    {
        var user = AppUser.Create(Guid.NewGuid(), "user", "Test User", "user@example.com", userRole);

        Assert.Equal(expected, user.HasRole(required));
    }

    #endregion

    #region Create tests

    [Fact]
    public void Create_SeedUser_IsActiveWithFields()
    {
        var id = Guid.NewGuid();

        var user = AppUser.Create(id, "s.supervisor", "Sam Supervisor", "sam@example.com", UserRole.Supervisor);

        Assert.Equal(id, user.Id);
        Assert.Equal("s.supervisor", user.UserName);
        Assert.Equal("Sam Supervisor", user.DisplayName);
        Assert.Equal(UserRole.Supervisor, user.Role);
        Assert.True(user.IsActive);
    }

    [Fact]
    public void Create_EmptyId_Throws()
    {
        Assert.Throws<ArgumentException>(() => AppUser.Create(Guid.Empty, "u", "U", "u@example.com", UserRole.Handler));
    }

    #endregion
}
