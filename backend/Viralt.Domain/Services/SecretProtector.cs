using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Viralt.Domain.Interfaces.Services;
using Viralt.DTO.Settings;

namespace Viralt.Domain.Services;

/// <summary>
/// AES-GCM 256 (<see cref="ISecretProtector"/>, feature 017, skill <c>pagamento-asaas</c>): random 12-byte
/// nonce per value, 16-byte tag, output = base64(nonce + tag + cipher). The key is
/// <c>Security:SecretEncryptionKey</c> (base64 of 32 bytes, <c>openssl rand -base64 32</c>); without a
/// valid key nothing is encrypted (cards are not saved) and decryption answers <c>null</c>.
/// </summary>
public class SecretProtector : ISecretProtector
{
    public const int KEY_BYTES = 32;
    public const int NONCE_BYTES = 12;
    public const int TAG_BYTES = 16;

    private readonly byte[] _key;

    public SecretProtector(IOptions<SecuritySettings> settings)
    {
        _key = ParseKey(settings?.Value?.SecretEncryptionKey);
    }

    public bool IsConfigured => _key != null;

    public string Protect(string plainText)
    {
        if (_key == null)
            throw new InvalidOperationException("Security:SecretEncryptionKey is not configured.");
        ArgumentNullException.ThrowIfNull(plainText);

        var plain = Encoding.UTF8.GetBytes(plainText);
        var output = new byte[NONCE_BYTES + TAG_BYTES + plain.Length];
        var nonce = output.AsSpan(0, NONCE_BYTES);
        var tag = output.AsSpan(NONCE_BYTES, TAG_BYTES);
        var cipher = output.AsSpan(NONCE_BYTES + TAG_BYTES);
        RandomNumberGenerator.Fill(nonce);
        using (var aes = new AesGcm(_key, TAG_BYTES))
            aes.Encrypt(nonce, plain, cipher, tag);
        CryptographicOperations.ZeroMemory(plain);
        return Convert.ToBase64String(output);
    }

    public string Unprotect(string protectedText)
    {
        if (_key == null || string.IsNullOrWhiteSpace(protectedText))
            return null;
        try
        {
            var input = Convert.FromBase64String(protectedText);
            if (input.Length <= NONCE_BYTES + TAG_BYTES)
                return null;
            var plain = new byte[input.Length - NONCE_BYTES - TAG_BYTES];
            using (var aes = new AesGcm(_key, TAG_BYTES))
                aes.Decrypt(input.AsSpan(0, NONCE_BYTES), input.AsSpan(NONCE_BYTES + TAG_BYTES),
                    input.AsSpan(NONCE_BYTES, TAG_BYTES), plain);
            var text = Encoding.UTF8.GetString(plain);
            CryptographicOperations.ZeroMemory(plain);
            return text;
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException)
        {
            return null;
        }
    }

    private static byte[] ParseKey(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        try
        {
            var key = Convert.FromBase64String(value.Trim());
            return key.Length == KEY_BYTES ? key : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
