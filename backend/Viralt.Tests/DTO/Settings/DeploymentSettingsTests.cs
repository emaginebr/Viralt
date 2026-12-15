using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Viralt.DTO.Settings;

namespace Viralt.Tests.DTO.Settings;

/// <summary>
/// T001/T006 (feature 020, research R2): <c>Deployment:Stage</c> bound from configuration — missing or
/// invalid resolves to Production (never breaks the binding); <c>Testing</c> defaults.
/// </summary>
public class DeploymentSettingsTests
{
    private static IServiceProvider Bind(Dictionary<string, string> values)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var services = new ServiceCollection();
        services.Configure<DeploymentSettings>(configuration.GetSection(DeploymentSettings.SECTION));
        services.Configure<TestingSettings>(configuration.GetSection(TestingSettings.SECTION));
        return services.BuildServiceProvider();
    }

    private static DeploymentSettings Deployment(params (string Key, string Value)[] values) =>
        Bind(values.ToDictionary(v => v.Key, v => v.Value)).GetRequiredService<IOptions<DeploymentSettings>>().Value;

    [Fact]
    public void Stage_ShouldBeProduction_WhenMissing()
    {
        var settings = Deployment();

        Assert.Equal(DeploymentStage.Production, settings.ResolvedStage);
        Assert.True(settings.IsProduction);
        Assert.Equal("production", settings.StageName);
    }

    [Theory]
    [InlineData("Development", DeploymentStage.Development, "development")]
    [InlineData("homologation", DeploymentStage.Homologation, "homologation")]
    [InlineData(" HOMOLOGATION ", DeploymentStage.Homologation, "homologation")]
    [InlineData("Production", DeploymentStage.Production, "production")]
    public void Stage_ShouldParseKnownValues_IgnoringCase(string value, DeploymentStage expected, string name)
    {
        var settings = Deployment(("Deployment:Stage", value));

        Assert.Equal(expected, settings.ResolvedStage);
        Assert.Equal(name, settings.StageName);
        Assert.Equal(expected == DeploymentStage.Production, settings.IsProduction);
    }

    [Theory]
    [InlineData("staging")]
    [InlineData("Homolog")]
    [InlineData("1")]
    [InlineData("7")]
    [InlineData("")]
    [InlineData("   ")]
    public void Stage_ShouldFallBackToProduction_WhenInvalid(string value)
    {
        var settings = Deployment(("Deployment:Stage", value));

        Assert.Equal(DeploymentStage.Production, settings.ResolvedStage);
        Assert.True(settings.IsProduction);
    }

    [Fact]
    public void Testing_ShouldDefaultToEmptyKeyAndTheTestDomain()
    {
        var testing = Bind(new()).GetRequiredService<IOptions<TestingSettings>>().Value;

        Assert.Equal(string.Empty, testing.ApiKey);
        Assert.False(testing.HasApiKey);
        Assert.Equal("e2e.viralt.test", testing.EmailDomain);
    }

    [Fact]
    public void Testing_ShouldBindKeyAndDomain()
    {
        var testing = Bind(new() { ["Testing:ApiKey"] = "k-123", ["Testing:EmailDomain"] = "@Other.Test " })
            .GetRequiredService<IOptions<TestingSettings>>().Value;

        Assert.True(testing.HasApiKey);
        Assert.Equal("Other.Test", testing.EmailDomain);
    }

    [Theory]
    [InlineData("owner-1@e2e.viralt.test", true)]
    [InlineData("Owner-1@E2E.Viralt.TEST", true)]
    [InlineData(" owner@e2e.viralt.test ", true)]
    [InlineData("owner@viralt.test", false)]
    [InlineData("owner@e2e.viralt.test.com", false)]
    [InlineData("owner@xe2e.viralt.test", false)]
    [InlineData("@e2e.viralt.test", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsTestEmail_ShouldMatchOnlyTheTestDomain(string email, bool expected) =>
        Assert.Equal(expected, new TestingSettings().IsTestEmail(email));

    [Fact]
    public void EmailDomain_ShouldFallBackToDefault_WhenBlank() =>
        Assert.Equal(TestingSettings.DEFAULT_EMAIL_DOMAIN, new TestingSettings { EmailDomain = "  " }.EmailDomain);
}
