using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Viralt.API.Controllers;
using Viralt.DTO.Environment;
using Viralt.DTO.Settings;

namespace Viralt.Tests.API.Controllers;

/// <summary>T003/T006 (feature 020) — anonymous <c>GET api/environment</c>.</summary>
public class EnvironmentControllerTests
{
    private static EnvironmentInfo Get(string stage, AsaasSettings asaas)
    {
        var sut = new EnvironmentController(Options.Create(new DeploymentSettings { Stage = stage }), Options.Create(asaas));
        var ok = Assert.IsType<OkObjectResult>(sut.Get());
        return Assert.IsType<EnvironmentInfo>(ok.Value);
    }

    [Fact]
    public void Get_ShouldReturnHomologationAndSandbox_InTheLocalDocker()
    {
        var info = Get("Homologation", new AsaasSettings { ApiKey = AsaasSettings.SANDBOX_KEY_PREFIX + "x", Environment = AsaasEnvironment.Sandbox });

        Assert.Equal("homologation", info.Stage);
        Assert.Equal("sandbox", info.Payments);
    }

    [Fact]
    public void Get_ShouldReturnProductionAndDisabled_WithoutConfiguration()
    {
        var info = Get(null, new AsaasSettings());

        Assert.Equal("production", info.Stage);
        Assert.Equal("disabled", info.Payments);
    }

    [Fact]
    public void Get_ShouldReturnProductionPayments_WithAProductionProvider()
    {
        var info = Get("Production", new AsaasSettings { ApiKey = AsaasSettings.PRODUCTION_KEY_PREFIX + "x", Environment = AsaasEnvironment.Production });

        Assert.Equal("production", info.Payments);
    }

    [Fact]
    public void Controller_ShouldBeAnonymous_OnTheLiteralRoute()
    {
        Assert.NotNull(typeof(EnvironmentController).GetCustomAttributes(typeof(AllowAnonymousAttribute), true).SingleOrDefault());
        var route = (RouteAttribute)typeof(EnvironmentController).GetCustomAttributes(typeof(RouteAttribute), true).Single();
        Assert.Equal("api/environment", route.Template);
    }
}
