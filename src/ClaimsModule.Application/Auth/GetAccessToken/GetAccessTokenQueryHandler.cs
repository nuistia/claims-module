using ClaimsModule.Application.Abstractions.Identity;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Common.Results;

namespace ClaimsModule.Application.Auth.GetAccessToken;

internal sealed class GetAccessTokenQueryHandler : IQueryHandler<GetAccessTokenQuery, AccessTokenDto>
{
    private readonly IUserDirectory _users;
    private readonly IAccessTokenIssuer _tokenIssuer;

    public GetAccessTokenQueryHandler(IUserDirectory users, IAccessTokenIssuer tokenIssuer)
    {
        _users = users;
        _tokenIssuer = tokenIssuer;
    }

    public async Task<Result<AccessTokenDto>> Handle(GetAccessTokenQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var user = await _users.FindByUserNameAsync(request.UserName.Trim(), cancellationToken);
        if (user is null || !user.IsActive)
        {
            return AuthErrors.UnknownUser;
        }

        var token = _tokenIssuer.Issue(user);
        return new AccessTokenDto(token.Token, token.ExpiresAt, CurrentUserDto.From(user));
    }
}
