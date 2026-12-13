namespace Viralt.Domain.Interfaces.Services;

/// <summary>
/// Symmetric encryption of application secrets at rest (feature 017): today only the saved card token
/// of the payment provider. AES-GCM 256 with the key <c>Security:SecretEncryptionKey</c> (base64 of 32
/// bytes). Plain values never reach a log.
/// </summary>
public interface ISecretProtector
{
    /// <summary>True when a valid key is configured (saving cards is possible).</summary>
    bool IsConfigured { get; }

    /// <summary>Encrypts <paramref name="plainText"/>: base64 of nonce (12) + tag (16) + cipher text.</summary>
    string Protect(string plainText);

    /// <summary>Decrypts a value of <see cref="Protect"/>; <c>null</c> when unreadable (wrong key, tampered, empty).</summary>
    string Unprotect(string protectedText);
}
