using Microsoft.AspNetCore.Identity;
using Viralt.Infra.Interfaces.AppServices;

namespace Viralt.Infra.AppServices;

/// <summary>PBKDF2-HMAC-SHA256 with salt (ASP.NET Core Identity v3 format), with rehash support.</summary>
public class PasswordHashAppService : IPasswordHashAppService
{
    private static readonly object HASH_OWNER = new();
    private readonly PasswordHasher<object> _hasher = new();

    public string Hash(string password) => _hasher.HashPassword(HASH_OWNER, password);

    public (bool Valid, bool NeedsRehash) Verify(string passwordHash, string password)
    {
        if (string.IsNullOrEmpty(passwordHash) || password == null)
            return (false, false);

        var result = _hasher.VerifyHashedPassword(HASH_OWNER, passwordHash, password);
        return (result != PasswordVerificationResult.Failed,
                result == PasswordVerificationResult.SuccessRehashNeeded);
    }
}
