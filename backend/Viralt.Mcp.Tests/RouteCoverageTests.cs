using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Viralt.API.Controllers;
using Viralt.Mcp.Tests.Tools;
using Viralt.Mcp.Tools;

namespace Viralt.Mcp.Tests;

/// <summary>
/// T042 — route coverage (FR-026): every route of an <c>[Authorize]</c> controller of <c>Viralt.API</c>
/// (class route + verb template) must be called by an MCP tool (<see cref="ToolRouteMap.RestRoutes"/>) or
/// be listed in <see cref="ToolRouteMap.Excluded"/>; the tools must be exactly the 61 of the contracts (013 + 014 + 015 + 016 +
/// the 3 billing tools of 017 + <c>dashboard_get_overview</c> of 018 + <c>campaign_end</c> of 020). A tool may also call an anonymous organizer-facing route (<c>GET api/Billing/plans</c>).
/// </summary>
public class RouteCoverageTests
{
    private sealed record ApiRoute(string HttpMethod, string Route, string Action);

    /// <summary>Organizer routes: actions of <c>[Authorize]</c> controllers (or actions with <c>[Authorize]</c>) that are not <c>[AllowAnonymous]</c>.</summary>
    private static List<ApiRoute> AuthorizedApiRoutes() => ApiRoutes(includeAnonymous: false);

    /// <summary>Every route of the API controllers, authorized or anonymous.</summary>
    private static List<ApiRoute> AllApiRoutes() => ApiRoutes(includeAnonymous: true);

    private static List<ApiRoute> ApiRoutes(bool includeAnonymous)
    {
        var routes = new List<ApiRoute>();
        var controllers = typeof(CampaignController).Assembly.GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract);

        foreach (var controller in controllers)
        {
            var classAuthorized = controller.GetCustomAttributes<AuthorizeAttribute>(inherit: true).Any();
            var classAnonymous = controller.GetCustomAttributes<AllowAnonymousAttribute>(inherit: true).Any();
            var name = controller.Name.EndsWith("Controller") ? controller.Name[..^"Controller".Length] : controller.Name;
            var prefix = (controller.GetCustomAttribute<RouteAttribute>(inherit: true)?.Template ?? string.Empty)
                .Replace("[controller]", name, StringComparison.OrdinalIgnoreCase);

            foreach (var action in controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (action.GetCustomAttribute<NonActionAttribute>() != null)
                    continue;
                var authorized = (classAuthorized || action.GetCustomAttributes<AuthorizeAttribute>().Any())
                                 && !classAnonymous && action.GetCustomAttribute<AllowAnonymousAttribute>() == null;
                if (!authorized && !includeAnonymous)
                    continue;

                foreach (var verb in action.GetCustomAttributes<HttpMethodAttribute>())
                {
                    var template = verb.Template;
                    var route = string.IsNullOrEmpty(template) ? prefix
                        : template.StartsWith('/') || template.StartsWith("~/") ? template.TrimStart('~', '/')
                        : $"{prefix.TrimEnd('/')}/{template}";
                    foreach (var method in verb.HttpMethods)
                        routes.Add(new ApiRoute(method, route.Trim('/'), $"{controller.Name}.{action.Name}"));
                }
            }
        }
        return routes;
    }

    [Fact]
    public void Reflection_ShouldFindTheOrganizerRoutes()
    {
        var routes = AuthorizedApiRoutes();

        routes.Should().Contain(new ApiRoute("DELETE", "api/Campaign/delete/{id}", "CampaignController.Delete"),
            "the reflection must resolve [controller] and the verb template");
        routes.Should().Contain(r => r.HttpMethod == "GET" && r.Route == "api/auth/me");
        routes.Should().NotContain(r => r.Route == "api/auth/login", "[AllowAnonymous] routes are not organizer routes");
        routes.Should().HaveCountGreaterThan(30);
    }

    [Fact]
    public void EveryAuthorizedApiRoute_ShouldHaveAnMcpToolOrBeExcluded()
    {
        var missing = AuthorizedApiRoutes()
            .Where(r => !ToolRouteMap.IsCovered(r.HttpMethod, r.Route) && !ToolRouteMap.IsExcluded(r.HttpMethod, r.Route))
            .Select(r => $"rota {r.HttpMethod} {r.Route} ({r.Action}) sem ferramenta MCP — ver FR-026: crie a ferramenta " +
                         "(ToolRouteMap.Tools + contracts/mcp-tools.md) ou adicione a rota a ToolRouteMap.Excluded")
            .ToList();

        missing.Should().BeEmpty(string.Join(Environment.NewLine, missing));
    }

    [Fact]
    public void EveryRestRouteCalledByATool_ShouldExistInTheApi()
    {
        // Feature 017: billing_plans_list reads the anonymous plan catalog, so anonymous routes count as existing.
        var api = AllApiRoutes();

        var unknown = ToolRouteMap.RestRoutes
            .Where(t => !api.Any(r => string.Equals(r.HttpMethod, t.HttpMethod, StringComparison.OrdinalIgnoreCase)
                                     && string.Equals(r.Route, t.Route.Trim('/'), StringComparison.OrdinalIgnoreCase)))
            .Select(t => $"ferramenta MCP chama {t.HttpMethod} {t.Route}, que não existe (ou não é [Authorize]) na API")
            .ToList();

        unknown.Should().BeEmpty(string.Join(Environment.NewLine, unknown));
    }

    [Fact]
    public void Tools_ShouldBeExactlyThe61OfTheContract()
    {
        var declared = ToolAnnotationsTests.Attributes().Keys.ToHashSet(StringComparer.Ordinal);
        var contract = ContractTools.All.ToHashSet(StringComparer.Ordinal);

        contract.Should().HaveCount(61);
        contract.Except(declared).Should().BeEmpty("every tool of contracts/mcp-tools.md must exist with the exact name ([McpServerTool(Name = ...)])");
        declared.Except(contract).Should().BeEmpty("no tool may exist outside contracts/mcp-tools.md");
    }

    [Fact]
    public void ToolRouteMap_ShouldDescribeExactlyTheDeclaredTools()
    {
        var declared = ToolAnnotationsTests.Attributes().Keys;

        ToolRouteMap.Tools.Keys.Should().BeEquivalentTo(declared);
        ToolRouteMap.Tools.Values.Should().OnlyContain(routes => routes.Count > 0);
    }

    [Fact]
    public void BillingPlansList_ShouldCallTheAnonymousPlanCatalog()
    {
        AllApiRoutes().Should().Contain(new ApiRoute("GET", "api/Billing/plans", "BillingController.Plans"));
        AuthorizedApiRoutes().Should().NotContain(r => r.Route == "api/Billing/plans", "the catalog is anonymous (landing page)");
        ToolRouteMap.Tools["billing_plans_list"].Should().ContainSingle()
            .Which.Should().Match<ToolRoute>(r => r.HttpMethod == "GET" && r.Target == "api/Billing/plans");
    }

    [Fact]
    public void Exclusions_ShouldKeepTokenManagementAndParticipantRoutesOutOfTheMcp()
    {
        ToolRouteMap.IsExcluded("POST", "api/AccessToken/insert").Should().BeTrue();
        ToolRouteMap.IsExcluded("POST", "api/Public/register").Should().BeTrue();
        ToolRouteMap.IsExcluded("PUT", "api/auth/me").Should().BeTrue();
        ToolRouteMap.IsExcluded("GET", "api/auth/me").Should().BeFalse("GET api/auth/me is account_get_profile");
        ToolRouteMap.IsCovered("GET", "api/auth/me").Should().BeTrue();
        ToolRouteMap.RestRoutes.Should().NotContain(r => r.Route.StartsWith("api/AccessToken", StringComparison.OrdinalIgnoreCase)
                                                         || r.Route.StartsWith("api/Public", StringComparison.OrdinalIgnoreCase));
    }
}
