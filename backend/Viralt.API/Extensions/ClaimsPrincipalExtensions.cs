using System.Security.Claims;
using Viralt.Domain.Exceptions;

namespace Viralt.API.Extensions;

public static class ClaimsPrincipalExtensions
{
    public const string USER_ID_CLAIM = "sub";
    public const string EMAIL_CLAIM = "email";

    /// <summary>
    /// Authenticated organizer id, read from the <c>sub</c> claim (MapInboundClaims = false).
    /// Never take the "who am I" id from the body or the query string.
    /// </summary>
    public static long GetUserId(this ClaimsPrincipal principal)
    {
        var value = principal?.FindFirstValue(USER_ID_CLAIM) ?? principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(value) || !long.TryParse(value, out var userId) || userId <= 0)
            throw new UnauthorizedException();
        return userId;
    }

    public static string GetEmail(this ClaimsPrincipal principal) => principal?.FindFirstValue(EMAIL_CLAIM);
}
