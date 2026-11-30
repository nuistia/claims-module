using ClaimsModule.Application.Abstractions.Identity;
using ClaimsModule.Application.Auth;
using ClaimsModule.Application.Auth.GetAccessToken;
using ClaimsModule.Application.Auth.GetCurrentUser;
using ClaimsModule.Application.Tests.TestDoubles;
using ClaimsModule.Domain.Common.Enums;
using ClaimsModule.Domain.Users.Enums;

namespace ClaimsModule.Application.Tests.Auth;

public class AuthQueryHandlerTests
{
    private static readonly UserAccount Supervisor = new(
        Guid.NewGuid(), "supervisor", "Claims Supervisor", "supervisor@claimsmodule.test", UserRole.Supervisor, true, Guid.NewGuid());

    private readonly FakeUserDirectory _users = new();

    #region GetAccessTokenQueryHandler tests

    [Fact]
    public async Task GetAccessToken_ActiveUser_ReturnsTokenAndUser()
    {
        _users.Users.Add(Supervisor);
        var handler = new GetAccessTokenQueryHandler(_users, new FakeTokenIssuer());

        var result = await handler.Handle(new GetAccessTokenQuery(" supervisor "), default);

        Assert.True(result.IsSuccess);
        Assert.Equal("token-for-supervisor", result.Value.AccessToken);
        Assert.Equal(FakeTokenIssuer.ExpiresAt, result.Value.ExpiresAt);
        Assert.Equal(new CurrentUserDto(Supervisor.Id, "supervisor", "Claims Supervisor", "supervisor@claimsmodule.test", "Supervisor"), result.Value.User);
    }

    [Fact]
    public async Task GetAccessToken_UnknownUser_FailsOnUserNameField()
    {
        var handler = new GetAccessTokenQueryHandler(_users, new FakeTokenIssuer());

        var result = await handler.Handle(new GetAccessTokenQuery("nobody"), default);

        Assert.Equal(AuthErrors.UnknownUser, result.Error);
        Assert.Equal("UserName", result.Error.Field);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
    }

    [Fact]
    public async Task GetAccessToken_InactiveUser_FailsLikeUnknownUser()
    {
        _users.Users.Add(Supervisor with { IsActive = false });
        var handler = new GetAccessTokenQueryHandler(_users, new FakeTokenIssuer());

        var result = await handler.Handle(new GetAccessTokenQuery("supervisor"), default);

        Assert.Equal(AuthErrors.UnknownUser, result.Error);
    }

    #endregion

    #region GetCurrentUserQueryHandler tests

    [Fact]
    public async Task GetCurrentUser_SignedIn_ReturnsUser()
    {
        _users.Users.Add(Supervisor);
        var handler = new GetCurrentUserQueryHandler(new FakeCurrentUser(Supervisor.Id), _users);

        var result = await handler.Handle(new GetCurrentUserQuery(), default);

        Assert.Equal("supervisor", result.Value.UserName);
    }

    [Fact]
    public async Task GetCurrentUser_UserNoLongerExists_ReturnsNotFound()
    {
        var handler = new GetCurrentUserQueryHandler(new FakeCurrentUser(Guid.NewGuid()), _users);

        var result = await handler.Handle(new GetCurrentUserQuery(), default);

        Assert.Equal(ErrorType.NotFound, result.Error.Type);
    }

    [Fact]
    public async Task GetCurrentUser_NoUser_ReturnsNotFound()
    {
        var handler = new GetCurrentUserQueryHandler(new FakeCurrentUser(null), _users);

        var result = await handler.Handle(new GetCurrentUserQuery(), default);

        Assert.Equal(AuthErrors.CurrentUserNotFound, result.Error);
    }

    #endregion
}
