using System;
using System.Text;

namespace Viralt.DTO.Settings
{
    /// <summary>JWT configuration (section <c>Jwt</c>, env vars <c>Jwt__*</c>).</summary>
    public class JwtSettings
    {
        public const string SECTION = "Jwt";
        public const int DEFAULT_EXPIRATION_DAYS = 90;
        public const int MIN_SECRET_BYTES = 32;

        public string Secret { get; set; } = string.Empty;
        public string Issuer { get; set; } = "viralt";
        public string Audience { get; set; } = "viralt";
        public int ExpirationDays { get; set; } = DEFAULT_EXPIRATION_DAYS;

        /// <summary>
        /// Fail-fast validation: the API must not start (and no token can be issued) with a
        /// missing/short secret or a non-positive expiration.
        /// </summary>
        public void Validate()
        {
            if (Encoding.UTF8.GetByteCount(Secret ?? string.Empty) < MIN_SECRET_BYTES)
                throw new InvalidOperationException(
                    $"Jwt:Secret deve ter pelo menos {MIN_SECRET_BYTES} bytes. Defina a variável de ambiente Jwt__Secret " +
                    "(ex.: openssl rand -base64 48) ou a chave Jwt:Secret nos user-secrets.");
            if (ExpirationDays <= 0)
                throw new InvalidOperationException("Jwt:ExpirationDays deve ser maior que zero.");
            if (string.IsNullOrWhiteSpace(Issuer))
                throw new InvalidOperationException("Jwt:Issuer não pode ser vazio.");
            if (string.IsNullOrWhiteSpace(Audience))
                throw new InvalidOperationException("Jwt:Audience não pode ser vazio.");
        }
    }
}
