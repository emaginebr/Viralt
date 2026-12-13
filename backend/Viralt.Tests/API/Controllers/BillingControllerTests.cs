using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Viralt.API.Controllers;
using Viralt.DTO.Billing;
using Viralt.DTO.Settings;

namespace Viralt.Tests.API.Controllers;

/// <summary>
/// T015 (feature 017, contracts/api-billing.md, FR-001/FR-002/FR-003) — <c>GET api/Billing/plans</c>: anonymous,
/// the four plans of the catalog in order with prices and limits (<c>null</c> = unlimited) and the payment
/// availability (<c>enabled</c> only with the provider key; the provider is never named in the JSON).
/// </summary>
public class BillingControllerTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static BillingController Controller(string apiKey = "", decimal minimumCharge = 0) => new(
        Options.Create(new AsaasSettings { ApiKey = apiKey }),
        Options.Create(new PaymentSettings { MinimumChargeBrl = minimumCharge }));

    private static (int Status, JsonElement Body) Read(IActionResult result)
    {
        var obj = Assert.IsAssignableFrom<ObjectResult>(result);
        var json = JsonSerializer.Serialize(obj.Value, obj.Value!.GetType(), Web);
        return (obj.StatusCode ?? 200, JsonDocument.Parse(json).RootElement.Clone());
    }

    private static JsonElement Plan(JsonElement body, string key) =>
        body.GetProperty("plans").EnumerateArray().Single(p => p.GetProperty("key").GetString() == key);

    private static int? IntOrNull(JsonElement e) => e.ValueKind == JsonValueKind.Null ? null : e.GetInt32();

    [Fact]
    public void Plans_ShouldBeAnonymousGet()
    {
        var method = typeof(BillingController).GetMethod(nameof(BillingController.Plans))!;

        Assert.NotNull(method.GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.Equal("plans", method.GetCustomAttribute<HttpGetAttribute>()!.Template);
        Assert.Equal("api/[controller]", typeof(BillingController).GetCustomAttribute<RouteAttribute>()!.Template);
    }

    [Fact]
    public void Plans_ShouldListTheFourPlansInOrder()
    {
        var (status, body) = Read(Controller().Plans());

        Assert.Equal(200, status);
        Assert.True(body.GetProperty("sucesso").GetBoolean());
        Assert.Equal(new[] { "free", "basic", "business", "enterprise" },
            body.GetProperty("plans").EnumerateArray().Select(p => p.GetProperty("key").GetString()));
        Assert.Equal(new[] { "Gratuito", "Basic", "Business", "Enterprise" },
            body.GetProperty("plans").EnumerateArray().Select(p => p.GetProperty("name").GetString()));
    }

    [Theory]
    [InlineData("free", 0.00, 1, 1, false, false, false, true, false)]
    [InlineData("basic", 49.90, 10, 3, true, true, false, false, false)]
    [InlineData("business", 99.90, null, 10, true, true, true, false, true)]
    [InlineData("enterprise", 199.90, null, null, true, true, true, false, false)]
    public void Plans_ShouldExposePriceAndLimitsOfTheCatalog(string key, double price, int? campaigns, int? brands,
        bool team, bool allSocial, bool mcp, bool badge, bool highlight)
    {
        var (_, body) = Read(Controller().Plans());
        var plan = Plan(body, key);
        var limits = plan.GetProperty("limits");

        Assert.Equal((decimal)price, plan.GetProperty("price").GetDecimal());
        Assert.Equal(highlight, plan.GetProperty("highlight").GetBoolean());
        Assert.Equal(campaigns, IntOrNull(limits.GetProperty("campaigns")));
        Assert.Equal(brands, IntOrNull(limits.GetProperty("brands")));
        Assert.Equal(team, limits.GetProperty("team").GetBoolean());
        Assert.Equal(allSocial, limits.GetProperty("allSocialActions").GetBoolean());
        Assert.Equal(mcp, limits.GetProperty("mcp").GetBoolean());
        Assert.Equal(badge, limits.GetProperty("viraltBadge").GetBoolean());
    }

    [Fact]
    public void Plans_ShouldMatchPlanCatalog()
    {
        var (_, body) = Read(Controller().Plans());

        foreach (var definition in PlanCatalog.All)
        {
            var limits = Plan(body, definition.Key).GetProperty("limits");
            Assert.Equal(definition.MaxCampaigns, IntOrNull(limits.GetProperty("campaigns")));
            Assert.Equal(definition.MaxBrands, IntOrNull(limits.GetProperty("brands")));
            Assert.Equal(definition.Price, Plan(body, definition.Key).GetProperty("price").GetDecimal());
        }
    }

    [Fact]
    public void Plans_ShouldDisablePayments_WhenTheProviderIsNotConfigured()
    {
        var (_, body) = Read(Controller(apiKey: "  ").Plans());
        var payments = body.GetProperty("payments");

        Assert.False(payments.GetProperty("enabled").GetBoolean());
        Assert.Equal(new[] { "pix", "boleto", "credit_card" },
            payments.GetProperty("methods").EnumerateArray().Select(m => m.GetString()));
        Assert.Equal(PaymentSettings.DEFAULT_MINIMUM_CHARGE_BRL, payments.GetProperty("minimumChargeBrl").GetDecimal());
    }

    [Fact]
    public void Plans_ShouldEnablePayments_WithTheConfiguredMinimum_WhenTheProviderHasAKey()
    {
        var (_, body) = Read(Controller(apiKey: "$aact_hmlg_abc", minimumCharge: 7.5m).Plans());
        var payments = body.GetProperty("payments");

        Assert.True(payments.GetProperty("enabled").GetBoolean());
        Assert.Equal(7.5m, payments.GetProperty("minimumChargeBrl").GetDecimal());
    }

    [Fact]
    public void Plans_ShouldNeverNameThePaymentProvider()
    {
        var (_, body) = Read(Controller(apiKey: "$aact_hmlg_abc").Plans());

        Assert.DoesNotContain("asaas", body.GetRawText(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("aact", body.GetRawText(), StringComparison.OrdinalIgnoreCase);
    }
}
