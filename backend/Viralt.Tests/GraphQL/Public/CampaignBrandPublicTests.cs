using System.Text.Json;
using HotChocolate;
using HotChocolate.Execution;
using HotChocolate.Types;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Viralt.Domain.Models;
using Viralt.DTO.Brand;
using Viralt.DTO.Campaign;
using Viralt.GraphQL;
using Viralt.GraphQL.Public.Types;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.AppServices;

namespace Viralt.Tests.GraphQL.Public;

/// <summary>
/// T026 / T032 (feature 014, contracts/graphql-public.md, research R3/R5/R8) — public GraphQL of the brand:
/// <c>BrandPublic</c> exposes only name, logo, website, contact e-mail (only with <c>showContactEmail</c>)
/// and profiles, never the owner, slug, custom domain, color, dates or campaigns; the raw <c>Brand</c>
/// navigation is not in the schema; <c>Campaign.logoImageUrl</c> = brand logo only (feature 015; the legacy
/// campaign logo is ignored and <c>logoImage</c> is always null); and
/// <c>CampaignEntry.targetUrl</c> comes resolved from the current brand profile when <c>useBrandProfile</c>.
/// The real schema (<see cref="GraphQLServiceExtensions.AddViraltGraphQL"/>) runs over an in-memory
/// <see cref="ViraltContext"/>.
/// </summary>
public class CampaignBrandPublicTests : IAsyncLifetime
{
    private const string Cdn = "https://cdn.viralt.test/";
    private const string Slug = "campanha-marca";

    private readonly string _databaseName = $"graphql-brand-{Guid.NewGuid():N}";
    private ServiceProvider _provider = null!;
    private IRequestExecutor _executor = null!;

    public async Task InitializeAsync()
    {
        var images = new Mock<IImageAppService>();
        images.Setup(i => i.GetImageUrl(It.IsAny<string>()))
            .Returns<string>(key => string.IsNullOrEmpty(key) ? null : Cdn + key);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ViraltContext>(o => o.UseInMemoryDatabase(_databaseName));
        services.AddSingleton(images.Object);
        services.AddViraltGraphQL();
        _provider = services.BuildServiceProvider();
        _executor = await _provider.GetRequestExecutorAsync();
    }

    public async Task DisposeAsync() => await _provider.DisposeAsync();

    // ---------- data ----------

    private Brand SeedBrand(bool showContactEmail, string logo = "campaigns/1/brand.png")
    {
        using var scope = _provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ViraltContext>();
        var brand = new Brand
        {
            UserId = 1,
            Name = "Pontua",
            Slug = "pontua-secreto",
            LogoImage = logo,
            PrimaryColor = "#ff00aa",
            CustomDomain = "promo.pontua.app",
            WebsiteUrl = "https://pontua.app",
            ContactEmail = "contato@pontua.app",
            ShowContactEmail = showContactEmail,
            CreatedAt = new DateTime(2026, 12, 1),
            Profiles = new List<BrandProfile>
            {
                new() { Network = (int)BrandNetwork.Instagram, Url = "https://www.instagram.com/pontua/", CreatedAt = new DateTime(2026, 12, 1) },
                new() { Network = (int)BrandNetwork.Link, Url = "https://apps.apple.com/app/id123", Label = "App Store", CreatedAt = new DateTime(2026, 12, 1) }
            }
        };
        context.Brands.Add(brand);
        context.SaveChanges();
        return brand;
    }

    private Campaign SeedCampaign(long? brandId, string legacyLogo = null, params CampaignEntry[] entries)
    {
        using var scope = _provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ViraltContext>();
        var campaign = new Campaign
        {
            UserId = 1, Title = "Campanha", Slug = Slug, Status = 2, IsPublished = true,
            BrandId = brandId, LogoImage = legacyLogo
        };
        foreach (var entry in entries)
            campaign.CampaignEntries.Add(entry);
        context.Campaigns.Add(campaign);
        context.SaveChanges();
        return campaign;
    }

    private void ChangeProfile(long brandId, BrandNetwork network, string url)
    {
        using var scope = _provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ViraltContext>();
        var profile = context.Set<BrandProfile>().Single(p => p.BrandId == brandId && p.Network == (int)network);
        profile.Url = url;
        context.SaveChanges();
    }

    private async Task<JsonElement> CampaignAsync(string selection)
    {
        var result = await _executor.ExecuteAsync($$"""{ campaign(slug: "{{Slug}}") { {{selection}} } }""");
        var json = JsonDocument.Parse(result.ToJson()).RootElement;
        Assert.False(json.TryGetProperty("errors", out var errors), errors.ToString());
        return json.GetProperty("data").GetProperty("campaign")[0];
    }

    private static string? Text(JsonElement element, string property) =>
        element.GetProperty(property).ValueKind == JsonValueKind.Null ? null : element.GetProperty(property).GetString();

    // ---------- schema ----------

    [Fact]
    public void BrandPublic_ShouldExposeOnlyThePublicFields()
    {
        var type = _executor.Schema.Types.OfType<ObjectType>().Single(t => t.Name == "BrandPublic");
        var fields = type.Fields.Where(f => !f.IsIntrospectionField).Select(f => f.Name).ToHashSet();

        Assert.Equal(new HashSet<string> { "brandId", "name", "logoImageUrl", "websiteUrl", "contactEmail", "profiles" }, fields);
        foreach (var hidden in new[] { "userId", "slug", "customDomain", "primaryColor", "createdAt", "updatedAt", "campaigns", "showContactEmail" })
            Assert.DoesNotContain(hidden, fields);
    }

    [Fact]
    public void BrandProfilePublic_ShouldExposeNetworkUrlAndLabel()
    {
        var type = _executor.Schema.Types.OfType<ObjectType>().Single(t => t.Name == "BrandProfilePublic");

        Assert.Equal(new HashSet<string> { "network", "url", "label" },
            type.Fields.Where(f => !f.IsIntrospectionField).Select(f => f.Name).ToHashSet());
    }

    [Fact]
    public void Schema_ShouldNotHaveTheRawBrandModel()
    {
        Assert.DoesNotContain(_executor.Schema.Types.OfType<ObjectType>(),
            t => t.RuntimeType == typeof(Brand) || t.RuntimeType == typeof(BrandProfile));
    }

    [Fact]
    public void Campaign_ShouldExposeBrandAsBrandPublic_AndNotTheOwner()
    {
        var campaign = _executor.Schema.Types.OfType<ObjectType>().Single(t => t is CampaignPublicType);

        Assert.Equal("BrandPublic", campaign.Fields["brand"].Type.NamedType().Name);
        Assert.DoesNotContain(campaign.Fields, f => f.Name == "userId");
        Assert.Contains(campaign.Fields, f => f.Name == "brandId");
    }

    [Fact]
    public void CampaignEntry_ShouldExposeUseBrandProfile()
    {
        var entry = _executor.Schema.Types.OfType<ObjectType>().Single(t => t.RuntimeType == typeof(CampaignEntry));

        Assert.Contains(entry.Fields, f => f.Name == "useBrandProfile");
        Assert.Contains(entry.Fields, f => f.Name == "targetUrl");
    }

    // ---------- execution: brand ----------

    [Fact]
    public async Task Campaign_ShouldReturnThePublicBrand_WithoutContactEmail_WhenNotShown()
    {
        var brand = SeedBrand(showContactEmail: false);
        SeedCampaign(brand.BrandId);

        var campaign = await CampaignAsync("brand { brandId name logoImageUrl websiteUrl contactEmail profiles { network url label } }");

        var json = campaign.GetProperty("brand");
        Assert.Equal(brand.BrandId, json.GetProperty("brandId").GetInt64());
        Assert.Equal("Pontua", Text(json, "name"));
        Assert.Equal(Cdn + "campaigns/1/brand.png", Text(json, "logoImageUrl"));
        Assert.Equal("https://pontua.app", Text(json, "websiteUrl"));
        Assert.Null(Text(json, "contactEmail"));
        var profiles = json.GetProperty("profiles").EnumerateArray().ToList();
        Assert.Equal(2, profiles.Count);
        Assert.Equal((int)BrandNetwork.Instagram, profiles[0].GetProperty("network").GetInt32());
        Assert.Equal("App Store", Text(profiles[1], "label"));
        var raw = campaign.GetRawText();
        Assert.DoesNotContain("pontua-secreto", raw);
        Assert.DoesNotContain("promo.pontua.app", raw);
        Assert.DoesNotContain("#ff00aa", raw);
    }

    [Fact]
    public async Task Campaign_ShouldReturnTheContactEmail_WhenTheBrandShowsIt()
    {
        var brand = SeedBrand(showContactEmail: true);
        SeedCampaign(brand.BrandId);

        var campaign = await CampaignAsync("brand { contactEmail }");

        Assert.Equal("contato@pontua.app", Text(campaign.GetProperty("brand"), "contactEmail"));
    }

    [Fact]
    public async Task Campaign_ShouldReturnNullBrand_ForALegacyCampaignWithoutBrand()
    {
        SeedCampaign(brandId: null, legacyLogo: "campaigns/1/legacy.png");

        var campaign = await CampaignAsync("brand { name } logoImageUrl");

        Assert.Equal(JsonValueKind.Null, campaign.GetProperty("brand").ValueKind);
        Assert.Equal(JsonValueKind.Null, campaign.GetProperty("logoImageUrl").ValueKind);
    }

    // ---------- execution: logoImageUrl ----------

    [Fact]
    public async Task LogoImageUrl_ShouldIgnoreTheLegacyCampaignLogo_AndUseTheBrandLogo()
    {
        var brand = SeedBrand(showContactEmail: false);
        SeedCampaign(brand.BrandId, legacyLogo: "campaigns/1/legacy.png");

        var campaign = await CampaignAsync("logoImageUrl logoImage");

        Assert.Equal(Cdn + "campaigns/1/brand.png", Text(campaign, "logoImageUrl"));
        Assert.Equal(JsonValueKind.Null, campaign.GetProperty("logoImage").ValueKind);
    }

    [Fact]
    public async Task LogoImageUrl_ShouldFallBackToTheBrandLogo()
    {
        var brand = SeedBrand(showContactEmail: false);
        SeedCampaign(brand.BrandId);

        var campaign = await CampaignAsync("logoImageUrl");

        Assert.Equal(Cdn + "campaigns/1/brand.png", Text(campaign, "logoImageUrl"));
    }

    [Fact]
    public async Task LogoImageUrl_ShouldBeNull_WhenNeitherHasALogo()
    {
        var brand = SeedBrand(showContactEmail: false, logo: null);
        SeedCampaign(brand.BrandId);

        var campaign = await CampaignAsync("logoImageUrl");

        Assert.Null(Text(campaign, "logoImageUrl"));
    }

    [Fact]
    public async Task LogoImageUrl_ShouldBeNull_WhenTheBrandHasNoLogo_EvenWithALegacyLogoStored()
    {
        var brand = SeedBrand(showContactEmail: false, logo: null);
        SeedCampaign(brand.BrandId, legacyLogo: "campaigns/1/legacy.png");

        var campaign = await CampaignAsync("logoImageUrl logoImage");

        Assert.Null(Text(campaign, "logoImageUrl"));
        Assert.Null(Text(campaign, "logoImage"));
        Assert.DoesNotContain("legacy", campaign.GetRawText());
    }

    // ---------- execution: entry targets (T032) ----------

    [Fact]
    public async Task TargetUrl_ShouldBeResolvedFromTheBrandProfile_AndFollowItsChanges()
    {
        var brand = SeedBrand(showContactEmail: false);
        SeedCampaign(brand.BrandId, null,
            new CampaignEntry { EntryType = (int)EntryActionType.InstagramFollow, Title = "Siga", Entries = 1, UseBrandProfile = true, SortOrder = 0 },
            new CampaignEntry { EntryType = (int)EntryActionType.VisitPage, Title = "Site", Entries = 1, UseBrandProfile = true, SortOrder = 1 },
            new CampaignEntry { EntryType = (int)EntryActionType.InstagramLike, Title = "Curta", Entries = 1, TargetUrl = "https://www.instagram.com/p/ABC123/", SortOrder = 2 });

        var before = (await CampaignAsync("campaignEntries { sortOrder targetUrl useBrandProfile }"))
            .GetProperty("campaignEntries").EnumerateArray().OrderBy(e => e.GetProperty("sortOrder").GetInt32()).ToList();

        Assert.Equal("https://www.instagram.com/pontua/", Text(before[0], "targetUrl"));
        Assert.True(before[0].GetProperty("useBrandProfile").GetBoolean());
        Assert.Equal("https://pontua.app", Text(before[1], "targetUrl"));
        Assert.Equal("https://www.instagram.com/p/ABC123/", Text(before[2], "targetUrl"));
        Assert.False(before[2].GetProperty("useBrandProfile").GetBoolean());

        ChangeProfile(brand.BrandId, BrandNetwork.Instagram, "https://www.instagram.com/pontua.oficial/");

        var after = (await CampaignAsync("campaignEntries { sortOrder targetUrl }"))
            .GetProperty("campaignEntries").EnumerateArray().OrderBy(e => e.GetProperty("sortOrder").GetInt32()).ToList();
        Assert.Equal("https://www.instagram.com/pontua.oficial/", Text(after[0], "targetUrl"));
    }
}
