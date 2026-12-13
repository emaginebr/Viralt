using System;
using System.Collections.Generic;

namespace Viralt.DTO.Settings
{
    /// <summary>Environment of the payment provider (skill <c>dotnet-asaas</c>).</summary>
    public enum AsaasEnvironment
    {
        Sandbox = 0,
        Production = 1
    }

    /// <summary>
    /// Payment provider settings (section <c>Asaas</c>, feature 017, skill <c>dotnet-asaas</c>). Secrets
    /// (<c>Asaas__ApiKey</c>, <c>Asaas__WebhookToken</c>) only in environment variables, never in Git.
    /// Payments are optional: without an API key the plans are shown but nothing is charged
    /// (<see cref="IsConfigured"/> = false, <c>payments.enabled = false</c>); with a key the whole
    /// configuration must be valid (<see cref="Validate"/>, checked at startup).
    /// </summary>
    public class AsaasSettings
    {
        public const string SECTION_NAME = "Asaas";
        public const string SANDBOX_API_URL = "https://api-sandbox.asaas.com/v3/";
        public const string PRODUCTION_API_URL = "https://api.asaas.com/v3/";
        public const string SANDBOX_KEY_PREFIX = "$aact_hmlg_";
        public const string PRODUCTION_KEY_PREFIX = "$aact_prod_";

        /// <summary>Sandbox (default, safe) or Production. Defines the URL when <see cref="ApiUrl"/> is empty.</summary>
        public AsaasEnvironment Environment { get; set; } = AsaasEnvironment.Sandbox;

        /// <summary>API key of the chosen environment. Only in secrets/env, never in Git.</summary>
        public string ApiKey { get; set; } = string.Empty;

        /// <summary>Optional: overrides the environment URL (e.g. proxy). Empty = default URL of the environment.</summary>
        public string ApiUrl { get; set; }

        /// <summary>Token sent by the provider in the <c>asaas-access-token</c> header of every webhook.</summary>
        public string WebhookToken { get; set; } = string.Empty;

        /// <summary>Identifies the application in the User-Agent header (required by the provider).</summary>
        public string UserAgent { get; set; } = "Viralt";

        public int TimeoutSeconds { get; set; } = 30;

        public bool IsProduction => Environment == AsaasEnvironment.Production;

        /// <summary>True when an API key is set: payments are enabled.</summary>
        public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);

        public string ResolveApiUrl()
        {
            var url = string.IsNullOrWhiteSpace(ApiUrl)
                ? (IsProduction ? PRODUCTION_API_URL : SANDBOX_API_URL)
                : ApiUrl.Trim();
            return url.EndsWith("/", StringComparison.Ordinal) ? url : url + "/";
        }

        /// <summary>Configuration errors. Messages name the item, never the value.</summary>
        public IReadOnlyList<string> Validate()
        {
            var errors = new List<string>();
            if (string.IsNullOrWhiteSpace(ApiKey))
                errors.Add("Asaas:ApiKey é obrigatório (use a variável Asaas__ApiKey ou user-secrets).");
            else if (IsProduction && ApiKey.StartsWith(SANDBOX_KEY_PREFIX, StringComparison.Ordinal))
                errors.Add("Asaas:ApiKey é uma chave de Sandbox e Asaas:Environment = Production.");
            else if (!IsProduction && ApiKey.StartsWith(PRODUCTION_KEY_PREFIX, StringComparison.Ordinal))
                errors.Add("Asaas:ApiKey é uma chave de Produção e Asaas:Environment = Sandbox.");

            if (string.IsNullOrWhiteSpace(WebhookToken))
                errors.Add("Asaas:WebhookToken é obrigatório (use a variável Asaas__WebhookToken).");
            if (!Uri.TryCreate(ResolveApiUrl(), UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
                errors.Add("Asaas:ApiUrl deve ser um endereço HTTPS.");
            if (TimeoutSeconds <= 0)
                errors.Add("Asaas:TimeoutSeconds deve ser maior que zero.");
            return errors;
        }
    }
}
