using ClaimsModule.Application.Abstractions;

namespace ClaimsModule.Application.Claims;

internal static class CurrentUserExtensions
{
    /// <summary>
    /// The acting user's id. Every claim endpoint requires a signed-in user (fallback auth policy), so a missing
    /// id is a programming error, not an expected failure.
    /// </summary>
    public static Guid RequiredUserId(this ICurrentUser currentUser) =>
        currentUser.UserId ?? throw new InvalidOperationException("This action needs a signed-in user.");
}
