using System;

namespace Viralt.DTO.Settings
{
    /// <summary>Stage of the deployment (feature 020, research R2).</summary>
    public enum DeploymentStage
    {
        Development = 1,
        Homologation = 2,
        Production = 3
    }

    /// <summary>
    /// Section <c>Deployment</c> (feature 020, research R2): where this instance runs, independent of
    /// <c>ASPNETCORE_ENVIRONMENT</c>. <see cref="Stage"/> is bound as text so a missing or invalid value never
    /// breaks the binding: it resolves to <see cref="DeploymentStage.Production"/> (the safe default, which
    /// disables the testing shortcut and the e-mail suppression).
    /// </summary>
    public class DeploymentSettings
    {
        public const string SECTION = "Deployment";

        /// <summary><c>Development</c> | <c>Homologation</c> | <c>Production</c> (case-insensitive).</summary>
        public string Stage { get; set; }

        /// <summary>Parsed <see cref="Stage"/>; missing or invalid → Production.</summary>
        public DeploymentStage ResolvedStage => Resolve(Stage);

        public bool IsProduction => ResolvedStage == DeploymentStage.Production;

        /// <summary>Lowercase name returned by <c>GET api/environment</c>.</summary>
        public string StageName => ResolvedStage.ToString().ToLowerInvariant();

        public static DeploymentStage Resolve(string stage)
        {
            var value = stage?.Trim();
            if (string.IsNullOrEmpty(value) || !char.IsLetter(value[0]))
                return DeploymentStage.Production;
            return Enum.TryParse<DeploymentStage>(value, ignoreCase: true, out var parsed)
                   && Enum.IsDefined(typeof(DeploymentStage), parsed)
                ? parsed
                : DeploymentStage.Production;
        }
    }
}
