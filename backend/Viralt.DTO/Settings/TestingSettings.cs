using System;

namespace Viralt.DTO.Settings
{
    /// <summary>
    /// Section <c>Testing</c> (feature 020, research R4/R5). <see cref="ApiKey"/> is a secret
    /// (<c>Testing__ApiKey</c>, never in appsettings): empty disables <c>POST api/testing/confirm-email</c>.
    /// <see cref="EmailDomain"/> is the only domain the shortcut confirms and whose e-mails are suppressed
    /// outside production.
    /// </summary>
    public class TestingSettings
    {
        public const string SECTION = "Testing";
        public const string DEFAULT_EMAIL_DOMAIN = "e2e.viralt.test";

        private string _emailDomain = DEFAULT_EMAIL_DOMAIN;

        public string ApiKey { get; set; } = string.Empty;

        /// <summary>Test domain without <c>@</c> (trimmed; blank → <see cref="DEFAULT_EMAIL_DOMAIN"/>).</summary>
        public string EmailDomain
        {
            get => _emailDomain;
            set
            {
                var domain = value?.Trim().TrimStart('@').Trim();
                _emailDomain = string.IsNullOrEmpty(domain) ? DEFAULT_EMAIL_DOMAIN : domain;
            }
        }

        public bool HasApiKey => !string.IsNullOrWhiteSpace(ApiKey);

        /// <summary>True when <paramref name="email"/> ends with <c>@{EmailDomain}</c> (case-insensitive).</summary>
        public bool IsTestEmail(string email)
        {
            var value = email?.Trim();
            if (string.IsNullOrEmpty(value))
                return false;
            var suffix = "@" + EmailDomain;
            return value.Length > suffix.Length && value.EndsWith(suffix, StringComparison.OrdinalIgnoreCase);
        }
    }
}
