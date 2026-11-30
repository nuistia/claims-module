using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Identity;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Common.Results;

namespace ClaimsModule.Application.Auth.GetCurrentUser;

internal sealed class GetCurrentUserQueryHandler : IQueryHandler<GetCurrentUserQuery, CurrentUserDto>
{
    private readonly ICurrentUser _currentUser;
    private readonly IUserDirectory _users;

    public GetCurrentUserQueryHandler(ICurrentUser currentUser, IUserDirectory users)
    {
        _currentUser = currentUser;
        _users = users;
    }

    public async Task<Result<CurrentUserDto>> Handle(GetCurrentUserQuery request, CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return AuthErrors.CurrentUserNotFound;
        }

        var user = await _users.FindByIdAsync(userId, cancellationToken);
        if (user is null)
        {
            return AuthErrors.CurrentUserNotFound;
        }

        return CurrentUserDto.From(user);
    }
}
