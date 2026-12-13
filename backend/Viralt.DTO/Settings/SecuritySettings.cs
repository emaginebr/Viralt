namespace Viralt.DTO.Settings
{
    /// <summary>
    /// Application secrets (section <c>Security</c>, feature 017). <see cref="SecretEncryptionKey"/>
    /// (env <c>Security__SecretEncryptionKey</c>, base64 of 32 bytes) encrypts the saved card tokens
    /// (AES-GCM). Only in secrets/env, never in Git.
    /// </summary>
    public class SecuritySettings
    {
        public const string SECTION = "Security";

        public string SecretEncryptionKey { get; set; } = string.Empty;
    }
}
