using System.ComponentModel;
using System.Net;
using System.Reflection;
using ModelContextProtocol.Server;
using Viralt.Mcp.Api;
using Viralt.Mcp.Tests.Helpers;
using Viralt.Mcp.Tools;

namespace Viralt.Mcp.Tests.Tools;

/// <summary>
/// T015 (feature 017, contracts/mcp-tools.md) — <c>billing_plans_list</c>: read only, calls
/// <c>GET api/Billing/plans</c> with the caller's token, returns plans + payments and a short summary; the
/// 403 <c>PLAN_LIMIT_REACHED</c> of any API call reaches the agent with the limit, usage and required plan.
/// </summary>
public class BillingToolsTests
{
    private const string PLANS = """
        {"plans":[
          {"key":"free","name":"Gratuito","price":0,"highlight":false,"limits":{"campaigns":1,"brands":1,"team":false,"allSocialActions":false,"mcp":false,"viraltBadge":true}},
          {"key":"basic","name":"Básico","price":49.9,"highlight":false,"limits":{"campaigns":5,"brands":3,"team":true,"allSocialActions":true,"mcp":false,"viraltBadge":false}},
          {"key":"business","name":"Business","price":149.9,"highlight":true,"limits":{"campaigns":null,"brands":10,"team":true,"allSocialActions":true,"mcp":true,"viraltBadge":false}},
          {"key":"enterprise","name":"Enterprise","price":499.9,"highlight":false,"limits":{"campaigns":null,"brands":null,"team":true,"allSocialActions":true,"mcp":true,"viraltBadge":false}}],
         "payments":{"enabled":true,"methods":["PIX","BOLETO","CREDIT_CARD"],"minimumChargeBrl":5}}
        """;

    private readonly McpHarness _h = new();
    private readonly BillingTools _sut;

    public BillingToolsTests()
    {
        _sut = _h.Tool<BillingTools>();
    }

    [Fact]
    public void BillingPlansList_ShouldBeReadOnlyIdempotentAndClosedWorld()
    {
        var attribute = typeof(BillingTools).GetMethod(nameof(BillingTools.BillingPlansList))!
            .GetCustomAttribute<McpServerToolAttribute>()!;

        attribute.Name.Should().Be("billing_plans_list");
        attribute.ReadOnly.Should().BeTrue();
        attribute.Idempotent.Should().BeTrue();
        attribute.OpenWorld.Should().BeFalse();
    }

    [Fact]
    public void BillingPlansList_DescriptionShouldExplainLimitsAndUpgradeInThePanel()
    {
        var description = typeof(BillingTools).GetMethod(nameof(BillingTools.BillingPlansList))!
            .GetCustomAttribute<DescriptionAttribute>()!.Description;

        description.Should().Contain("PLAN_LIMIT_REACHED").And.Contain("null = unlimited").And.Contain("mcp")
            .And.Contain("viraltBadge").And.Contain("panel");
    }

    [Fact]
    public async Task BillingPlansList_ShouldGetTheCatalogWithTheToken_AndReturnPlansAndPayments()
    {
        _h.Api.OnJson("GET", "api/Billing/plans", PLANS);

        var result = await _sut.BillingPlansList();

        McpHarness.ShouldSucceed(result);
        _h.Api.Requests.Should().ContainSingle(r => r.Method == "GET" && r.Path == "api/Billing/plans"
            && r.Authorization == "Bearer " + McpHarness.TOKEN);
        var structured = McpHarness.Structured(result);
        var plans = structured["plans"]!.AsArray();
        plans.Select(p => p!["key"]!.GetValue<string>()).Should().Equal("free", "basic", "business", "enterprise");
        plans[0]!["limits"]!["mcp"]!.GetValue<bool>().Should().BeFalse();
        plans[3]!["limits"]!["brands"].Should().BeNull();
        structured["payments"]!["enabled"]!.GetValue<bool>().Should().BeTrue();
        McpHarness.Text(result).Should().StartWith("4 plans:").And.Contain("Gratuito R$ 0").And.Contain("Business R$ 149.9");
    }

    [Fact]
    public async Task BillingPlansList_ShouldReturnAnEmptyList_WhenTheApiHasNoPlans()
    {
        _h.Api.OnJson("GET", "api/Billing/plans", """{"plans":[],"payments":null}""");

        var result = await _sut.BillingPlansList();

        McpHarness.ShouldSucceed(result);
        McpHarness.Structured(result)["plans"]!.AsArray().Should().BeEmpty();
        McpHarness.Text(result).Should().StartWith("0 plans");
    }

    [Fact]
    public async Task BillingPlansList_ShouldReturnUpstreamError_WhenTheApiFails()
    {
        _h.Api.On("GET", "api/Billing/plans", HttpStatusCode.InternalServerError, "boom");

        McpHarness.ErrorCode(await _sut.BillingPlansList()).Should().Be(ApiErrorCodes.UPSTREAM_ERROR);
    }

    [Fact]
    public async Task AnyTool_ShouldForwardPlanLimitReachedOfMcp_WhenThePlanDoesNotIncludeMcp()
    {
        // The API handler answers 403 PLAN_LIMIT_REACHED (limit: mcp) for every PAT request on a plan without MCP.
        _h.Api.On("GET", "api/Billing/plans", HttpStatusCode.Forbidden,
            """{"sucesso":false,"mensagem":"O MCP está disponível nos planos Business e Enterprise.","erros":[],"code":"PLAN_LIMIT_REACHED","limit":"mcp","current":null,"max":null,"requiredPlan":"business"}""");

        var result = await _sut.BillingPlansList();

        McpHarness.ErrorCode(result).Should().Be(ApiErrorCodes.PLAN_LIMIT_REACHED);
        var text = McpHarness.Text(result);
        text.Should().StartWith("PLAN_LIMIT_REACHED: O MCP está disponível nos planos Business e Enterprise.")
            .And.Contain("limit: mcp").And.Contain("requiredPlan: business").And.NotContain("usage:");
    }

    [Fact]
    public async Task AnyTool_ShouldUseTheDefaultMessage_WhenPlanLimitComesWithoutMessage()
    {
        _h.Api.On("GET", "api/Billing/plans", HttpStatusCode.Forbidden,
            """{"sucesso":false,"erros":[],"code":"PLAN_LIMIT_REACHED","limit":"campaigns","current":1,"max":1}""");

        var result = await _sut.BillingPlansList();

        McpHarness.ErrorCode(result).Should().Be(ApiErrorCodes.PLAN_LIMIT_REACHED);
        McpHarness.Text(result).Should().StartWith("PLAN_LIMIT_REACHED: " + ApiErrorCodes.PLAN_LIMIT_REACHED_MESSAGE)
            .And.Contain("usage: 1 of 1");
    }
    // ---------------------------------------------------------------- T028: billing_subscription_get / billing_orders_list

    private const string SUBSCRIPTION = """
        {"sucesso":true,"subscription":{"planKey":"business","planName":"Business","planRenewsAt":"2027-01-10T02:59:59",
          "status":"active","billingCycle":"monthly","nextDueDate":"2027-01-10T02:59:59","nextChargeAmount":99.9,
          "paymentMethod":"credit_card","card":{"brand":"VISA","last4":"1111"},"scheduledPlanKey":"basic",
          "cancelAtPeriodEnd":false,"overdue":false,"pendingOrderId":null,
          "usage":{"campaigns":3,"brands":2,"members":1},"limits":{"campaigns":null,"brands":10}}}
        """;

    [Theory]
    [InlineData(nameof(BillingTools.BillingSubscriptionGet), "billing_subscription_get")]
    [InlineData(nameof(BillingTools.BillingOrdersList), "billing_orders_list")]
    public void NewBillingTools_ShouldBeReadOnlyIdempotentAndClosedWorld(string method, string name)
    {
        var attribute = typeof(BillingTools).GetMethod(method)!.GetCustomAttribute<McpServerToolAttribute>()!;

        attribute.Name.Should().Be(name);
        attribute.ReadOnly.Should().BeTrue();
        attribute.Idempotent.Should().BeTrue();
        attribute.OpenWorld.Should().BeFalse();
    }

    [Theory]
    [InlineData(nameof(BillingTools.BillingSubscriptionGet))]
    [InlineData(nameof(BillingTools.BillingOrdersList))]
    public void NewBillingTools_DescriptionShouldNeverNameTheProvider(string method)
    {
        var description = typeof(BillingTools).GetMethod(method)!.GetCustomAttribute<DescriptionAttribute>()!.Description;

        description.Should().NotContainEquivalentOf("asaas");
    }

    [Fact]
    public void BillingSubscriptionGet_DescriptionShouldSayThatPaymentIsOnlyInThePanel()
    {
        typeof(BillingTools).GetMethod(nameof(BillingTools.BillingSubscriptionGet))!
            .GetCustomAttribute<DescriptionAttribute>()!.Description.Should().Contain("only in the Viralt panel");
    }

    [Fact]
    public async Task BillingSubscriptionGet_ShouldGetTheSubscriptionWithTheToken()
    {
        _h.Api.OnJson("GET", "api/Billing/subscription", SUBSCRIPTION);

        var result = await _sut.BillingSubscriptionGet();

        McpHarness.ShouldSucceed(result);
        _h.Api.Requests.Should().ContainSingle(r => r.Method == "GET" && r.Path == "api/Billing/subscription"
            && r.Authorization == "Bearer " + McpHarness.TOKEN);
        var subscription = McpHarness.Structured(result)["subscription"]!;
        subscription["planKey"]!.GetValue<string>().Should().Be("business");
        subscription["scheduledPlanKey"]!.GetValue<string>().Should().Be("basic");
        subscription["card"]!["last4"]!.GetValue<string>().Should().Be("1111");
        McpHarness.Text(result).Should().StartWith("Plan Business (status active, paid until");
    }

    [Fact]
    public async Task BillingSubscriptionGet_FreeAccount_ShouldSummarizeWithoutPaidUntil()
    {
        _h.Api.OnJson("GET", "api/Billing/subscription",
            """{"sucesso":true,"subscription":{"planKey":"free","planName":"Gratuito","planRenewsAt":null,"status":null}}""");

        var result = await _sut.BillingSubscriptionGet();

        McpHarness.ShouldSucceed(result);
        McpHarness.Text(result).Should().Contain("Plan Gratuito").And.NotContain("paid until");
    }

    [Fact]
    public async Task BillingSubscriptionGet_ShouldReturnUpstreamError_WhenTheApiFails()
    {
        _h.Api.On("GET", "api/Billing/subscription", HttpStatusCode.InternalServerError, "boom");

        McpHarness.ErrorCode(await _sut.BillingSubscriptionGet()).Should().Be(ApiErrorCodes.UPSTREAM_ERROR);
    }

    [Fact]
    public async Task BillingOrdersList_ShouldUseTheDefaultPage_AndReturnNextSkip()
    {
        _h.Api.OnJson("GET", "api/Billing/orders?skip=0&take=20", """
            {"sucesso":true,"items":[
              {"orderId":9,"kind":"renewal","planKey":"business","amount":99.9,"paymentMethod":"pix","status":"paid","createdAt":"2026-12-10T00:00:00"},
              {"orderId":8,"kind":"subscription","planKey":"business","amount":99.9,"paymentMethod":"pix","status":"expired","createdAt":"2026-11-10T00:00:00"}],
             "hasMore":true}
            """);

        var result = await _sut.BillingOrdersList();

        McpHarness.ShouldSucceed(result);
        _h.Api.Requests.Should().ContainSingle(r => r.PathAndQuery == "api/Billing/orders?skip=0&take=20"
            && r.Authorization == "Bearer " + McpHarness.TOKEN);
        var page = McpHarness.Structured(result);
        page["items"]!.AsArray().Should().HaveCount(2);
        page["hasMore"]!.GetValue<bool>().Should().BeTrue();
        page["nextSkip"]!.GetValue<int>().Should().Be(2);
    }

    [Fact]
    public async Task BillingOrdersList_ShouldClampTakeTo100_AndAnswerNoNextSkipOnTheLastPage()
    {
        _h.Api.OnJson("GET", "api/Billing/orders?skip=40&take=100", """{"sucesso":true,"items":[],"hasMore":false}""");

        var result = await _sut.BillingOrdersList(skip: 40, take: 500);

        McpHarness.ShouldSucceed(result);
        _h.Api.Requests.Should().ContainSingle(r => r.PathAndQuery == "api/Billing/orders?skip=40&take=100");
        var page = McpHarness.Structured(result);
        page["hasMore"]!.GetValue<bool>().Should().BeFalse();
        page["nextSkip"].Should().BeNull();
    }

    [Fact]
    public void ToolRouteMap_ShouldMapTheNewTools_AndKeepThePaymentRoutesOutOfMcp()
    {
        ToolRouteMap.Tools["billing_subscription_get"].Should().ContainSingle();
        ToolRouteMap.Tools["billing_orders_list"].Should().ContainSingle();
        ToolRouteMap.Tools.Keys.Should().NotContain(k => k.Contains("pay") || k.Contains("checkout") || k.Contains("cancel_subscription"));
    }
}
