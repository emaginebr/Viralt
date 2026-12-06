using System;
using System.Collections.Generic;
using System.Linq;

namespace Viralt.DTO.Settings
{
    /// <summary>
    /// S3 (or compatible) storage settings, section <c>S3</c>. Keys follow the constitution
    /// (<c>S3__BucketName</c>, <c>S3__Prefix</c>, <c>S3__Region</c>, <c>S3__ServiceUrl</c>,
    /// <c>S3__PublicBaseUrl</c>, <c>S3__AccessKey</c>, <c>S3__SecretKey</c>). <see cref="Prefix"/>
    /// is the project folder (<c>Folder</c> in the dotnet-s3 skill) and <see cref="PublicBaseUrl"/>
    /// the public base (<c>PublicUrl</c> in the skill).
    /// </summary>
    public class S3Setting
    {
        public string BucketName { get; set; } = "emagine";
        public string Prefix { get; set; } = "viralt/";
        public string Region { get; set; } = string.Empty;
        public string ServiceUrl { get; set; } = string.Empty;
        public string PublicBaseUrl { get; set; } = string.Empty;

        /// <summary>SECRET: only in .env (VIRALT_S3_ACCESS_KEY) or cluster secrets; never in appsettings/Git.</summary>
        public string AccessKey { get; set; } = string.Empty;

        /// <summary>SECRET: only in .env (VIRALT_S3_SECRET_KEY) or cluster secrets; never in appsettings/Git.</summary>
        public string SecretKey { get; set; } = string.Empty;

        /// <summary>Prefix without surrounding slashes and with a trailing <c>/</c> ("" when empty).</summary>
        public string NormalizedPrefix
        {
            get
            {
                var prefix = (Prefix ?? string.Empty).Trim().Trim('/');
                return string.IsNullOrEmpty(prefix) ? string.Empty : prefix + "/";
            }
        }

        /// <summary>
        /// Configuration errors (empty when valid). Called on first use of the storage, not at
        /// startup (constitution: missing S3 configuration fails on first use). Credentials are
        /// optional as a pair: both empty means the default AWS credential chain.
        /// </summary>
        public IEnumerable<string> Validate()
        {
            if (string.IsNullOrWhiteSpace(BucketName))
                yield return "S3__BucketName não configurado.";

            var hasServiceUrl = !string.IsNullOrWhiteSpace(ServiceUrl);
            if (hasServiceUrl && !IsHttpUrl(ServiceUrl))
                yield return "S3__ServiceUrl deve ser uma URL http(s) absoluta.";
            if (!hasServiceUrl && string.IsNullOrWhiteSpace(Region))
                yield return "S3__Region não configurado (obrigatório quando S3__ServiceUrl está vazio).";

            var prefix = (Prefix ?? string.Empty).Trim();
            if (prefix.Contains('\\') || prefix.Trim('/').Split('/').Any(s => s is "." or ".."))
                yield return "S3__Prefix não pode conter '\\', '.' ou '..'.";

            if (!string.IsNullOrWhiteSpace(PublicBaseUrl) && !IsHttpUrl(PublicBaseUrl))
                yield return "S3__PublicBaseUrl deve ser uma URL http(s) absoluta.";

            var hasAccessKey = !string.IsNullOrWhiteSpace(AccessKey);
            var hasSecretKey = !string.IsNullOrWhiteSpace(SecretKey);
            if (hasAccessKey && !hasSecretKey)
                yield return "S3__SecretKey não configurado (defina VIRALT_S3_SECRET_KEY no .env; S3__AccessKey foi informada).";
            if (!hasAccessKey && hasSecretKey)
                yield return "S3__AccessKey não configurado (defina VIRALT_S3_ACCESS_KEY no .env; S3__SecretKey foi informada).";
        }

        private static bool IsHttpUrl(string value) =>
            Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }
}
