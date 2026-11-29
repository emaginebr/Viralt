namespace Viralt.Infra.Interfaces.AppServices;

/// <summary>Password hashing (ASP.NET Core Identity PasswordHasher, PBKDF2 with salt).</summary>
public interface IPasswordHashAppService
{
    string Hash(string password);
    /// <returns>(valid, needs rehash with the current algorithm parameters).</returns>
    (bool Valid, bool NeedsRehash) Verify(string passwordHash, string password);
}
