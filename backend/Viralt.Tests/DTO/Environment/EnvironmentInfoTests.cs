using Viralt.DTO.Environment;
using Viralt.DTO.Settings;

namespace Viralt.Tests.DTO.Environment;

/// <summary>
/// T003/T006 (feature 020, contracts/api-environment-testing.md): <c>payments</c> derived from the
/// existing <c>Asaas</c> settings and <c>stage</c> from <c>Deployment:Stage</c>.
/// </summary>
public class EnvironmentInfoTests
{
    [Fact]
    public void Payments_ShouldBeDisabled_WithoutApiKey() =>
        Assert.Equal("disabled", EnvironmentInfo.PaymentsMode(new AsaasSettings { ApiKey = "", Environment = AsaasEnvironment.Production }));

    [Fact]
    public void Payments_ShouldBeDisabled_WithoutSettings() =>
        Assert.Equal("disabled", EnvironmentInfo.PaymentsMode(null));

    [Fact]
    public void Payments_ShouldBeSandbox_WhenTheEnvironmentIsSandbox() =>
        Assert.Equal("sandbox", EnvironmentInfo.PaymentsMode(new AsaasSettings
        {
            ApiKey = AsaasSettings.SANDBOX_KEY_PREFIX + "abc",
            Environment = AsaasEnvironment.Sandbox
        }));

    [Fact]
    public void Payments_ShouldBeProduction_WhenTheEnvironmentIsProduction() =>
        Assert.Equal("production", EnvironmentInfo.PaymentsMode(new AsaasSettings
        {
            ApiKey = AsaasSettings.PRODUCTION_KEY_PREFIX + "abc",
            Environment = AsaasEnvironment.Production
        }));

    [Fact]
    public void Create_ShouldExposeOnlyStageAndPayments()
    {
        var info = EnvironmentInfo.Create(new DeploymentSettings { Stage = "Homologation" },
            new AsaasSettings { ApiKey = AsaasSettings.SANDBOX_KEY_PREFIX + "abc" });

        Assert.Equal("homologation", info.Stage);
        Assert.Equal("sandbox", info.Payments);
        Assert.Equal(new[] { "Payments", "Stage" }, typeof(EnvironmentInfo).GetProperties().Select(p => p.Name).OrderBy(n => n));
    }

    [Fact]
    public void Create_ShouldDefaultToProductionStage() =>
        Assert.Equal("production", EnvironmentInfo.Create(null, null).Stage);
}
