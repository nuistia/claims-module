using ClaimsModule.API.Idempotency;
using ClaimsModule.Application.Auth;
using ClaimsModule.Application.Auth.GetAccessToken;
using ClaimsModule.Application.Auth.GetCurrentUser;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClaimsModule.API.Controllers;

/// <summary>Mock sign-in for the seeded handler, supervisor and manager (spec 3; ARCHITECTURE.md, section 4.8).</summary>
[Route("api/auth")]
public sealed class AuthController : ApiControllerBase
{
    public AuthController(ISender sender)
        : base(sender)
    {
    }

    /// <summary>Returns a signed JWT for a seeded user. Dev/test only: there is no password.</summary>
    [HttpPost("token")]
    [AllowAnonymous]
    [SkipIdempotency]
    [ProducesResponseType<AccessTokenDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GetToken(GetAccessTokenRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return OkOrProblem(await Sender.Send(new GetAccessTokenQuery(request.UserName ?? string.Empty), cancellationToken));
    }

    /// <summary>The signed-in user.</summary>
    [HttpGet("me")]
    [ProducesResponseType<CurrentUserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetCurrentUser(CancellationToken cancellationToken) =>
        OkOrProblem(await Sender.Send(new GetCurrentUserQuery(), cancellationToken));
}

/// <summary>Body of <c>POST /api/auth/token</c>. Nullable so a missing value reaches the validator (422), not model binding.</summary>
public sealed record GetAccessTokenRequest(string? UserName);
