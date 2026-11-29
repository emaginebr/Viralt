namespace Viralt.Infra.Interfaces.AppServices;

/// <summary>Issues the organizer JWT (HS256, claims sub/email/name/jti).</summary>
public interface ITokenService
{
    /// <returns>The serialized token and its UTC expiration (equal to the <c>exp</c> claim).</returns>
    (string Token, DateTime ExpiresAt) Generate(long userId, string email, string name, IEnumerable<string> roles = null);
}
