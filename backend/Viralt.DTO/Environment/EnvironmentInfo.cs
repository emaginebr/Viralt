using Viralt.DTO.Settings;

namespace Viralt.DTO.Environment
{
    /// <summary>
    /// Body of the anonymous <c>GET api/environment</c> (feature 020, contracts/api-environment-testing.md):
    /// <c>{ "stage": "development|homologation|production", "payments": "disabled|sandbox|production" }</c>.
    /// Only two enums: no secret nor account data.
    /// </summary>
    public class EnvironmentInfo
    {
        public const string PAYMENTS_DISABLED = "disabled";
        public const string PAYMENTS_SANDBOX = "sandbox";
        public const string PAYMENTS_PRODUCTION = "production";

        public string Stage { get; set; }
        public string Payments { get; set; }

        /// <summary>Payments: no provider key → disabled; <c>Asaas:Environment=Sandbox</c> → sandbox; else production.</summary>
        public static string PaymentsMode(AsaasSettings asaas)
        {
            if (asaas == null || !asaas.IsConfigured)
                return PAYMENTS_DISABLED;
            return asaas.IsProduction ? PAYMENTS_PRODUCTION : PAYMENTS_SANDBOX;
        }

        public static EnvironmentInfo Create(DeploymentSettings deployment, AsaasSettings asaas) => new()
        {
            Stage = (deployment ?? new DeploymentSettings()).StageName,
            Payments = PaymentsMode(asaas)
        };
    }
}
