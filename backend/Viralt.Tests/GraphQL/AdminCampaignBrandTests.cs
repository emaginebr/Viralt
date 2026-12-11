using System.Security.Claims;
using System.Text.Json;
using HotChocolate;
using HotChocolate.Execution;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Viralt.Domain.Models;
using Viralt.GraphQL;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.AppServices;

namespace Viralt.Tests.GraphQL;

/// <summary>
/// T020 / T028 (feature 015, contracts/api-performance.md, research R7) — admin GraphQL:
/// <c>campaigns(where: { brandId: { eq } })</c> returns only the campaigns of that brand that belong to the
/// organizer of the token, and <c>logoImageUrl</c> is always the brand logo (legacy <c>logoImage</c> ignored;
/// brand without logo → null). Real schema (<see cref="GraphQLServiceExtensions.AddViraltGraphQL"/>) over
/// an in-memory <see cref="ViraltContext"/>.
/// </summary>
public class AdminCampaignBrandTests : IAsyncLifetime
{
    private const long Owner = 1;
    private const long OtherOwner = 2;
    private const string Cdn = "https://cdn.viralt.test/";

    private readonly string _databaseName = $"graphql-admin-brand-{Guid.NewGuid():N}";
    private ServiceProvider _provider = null!;
    private IRequestExecutor _executor = null!;

    private long _brandA;
    private long _brandB;
    private long _brandWithoutLogo;
    private long _foreignBrand;

    public async Task InitializeAsync()
    {
        var images = new Mock<IImageAppService>();
        images.Setup(i => i.GetImageUrl(It.IsAny<string>()))
            .Returns<string>(key => string.IsNullOrEmpty(key) ? null : Cdn + key);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthorizationCore();
        services.AddDbContext<ViraltContext>(o => o.UseInMemoryDatabase(_databaseName));
        services.AddSingleton(images.Object);
        // Feature 016: admin queries are scoped by IAccessService.ReadableOwnerIds (no teams here).
        services.AddScoped(_ => Viralt.Tests.Helpers.OwnOnlyAccessService.Create());
        services.AddViraltGraphQL();
        _provider = services.BuildServiceProvider();
        _executor = await _provider.GetRequestExecutorAsync();
        Seed();
    }

    public async Task DisposeAsync() => await _provider.DisposeAsync();

    private void Seed()
    {
        using var scope = _provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ViraltContext>();
        Brand NewBrand(long userId, string name, string logo) => new()
        {
            UserId = userId, Name = name, Slug = name.ToLowerInvariant().Replace(' ', '-'), LogoImage = logo,
            CreatedAt = new DateTime(2026, 12, 1)
        };
        var brandA = NewBrand(Owner, "Marca A", "campaigns/1/brand-a.png");
        var brandB = NewBrand(Owner, "Marca B", "campaigns/1/brand-b.png");
        var noLogo = NewBrand(Owner, "Sem Logo", null);
        var foreign = NewBrand(OtherOwner, "Alheia", "campaigns/2/alheia.png");
        context.Brands.AddRange(brandA, brandB, noLogo, foreign);
        context.SaveChanges();
        _brandA = brandA.BrandId;
        _brandB = brandB.BrandId;
        _brandWithoutLogo = noLogo.BrandId;
        _foreignBrand = foreign.BrandId;

        Campaign NewCampaign(long userId, string slug, long? brandId, string legacyLogo = null) => new()
        {
            UserId = userId, Title = slug, Slug = slug, Status = 2, IsPublished = true, BrandId = brandId,
            LogoImage = legacyLogo
        };
        context.Campaigns.AddRange(
            NewCampaign(Owner, "a-1", _brandA, legacyLogo: "campaigns/1/legacy.png"),
            NewCampaign(Owner, "a-2", _brandA),
            NewCampaign(Owner, "b-1", _brandB),
            NewCampaign(Owner, "sem-logo", _brandWithoutLogo, legacyLogo: "campaigns/1/legacy-2.png"),
            NewCampaign(Owner, "legado", null, legacyLogo: "campaigns/1/legacy-3.png"),
            // Another owner using the id of a brand of Owner (inconsistent data) must still be invisible.
            NewCampaign(OtherOwner, "alheia-a", _brandA),
            NewCampaign(OtherOwner, "alheia-f", _foreignBrand));
        context.SaveChanges();
    }

    private static ClaimsPrincipal Organizer(long userId) =>
        new(new ClaimsIdentity(new[] { new Claim("sub", userId.ToString()) }, "Test"));

    private async Task<JsonElement> ExecuteAsync(string query, IReadOnlyDictionary<string, object?> variables, long userId = Owner)
    {
        var request = OperationRequestBuilder.New()
            .SetDocument(query)
            .SetVariableValues(variables)
            .SetGlobalState(nameof(ClaimsPrincipal), Organizer(userId))
            .Build();
        var result = await _executor.ExecuteAsync(request);
        var root = JsonDocument.Parse(result.ToJson()).RootElement;
        Assert.False(root.TryGetProperty("errors", out var errors), errors.ToString());
        return root.GetProperty("data");
    }

    private const string ListByBrand = """
        query ListCampaigns($skip: Int, $take: Int, $brandId: Long!) {
          campaigns(skip: $skip, take: $take, where: { and: [ { brandId: { eq: $brandId } } ] }) {
            items { campaignId slug brandId logoImage logoImageUrl }
            totalCount
          }
        }
        """;

    private async Task<List<JsonElement>> CampaignsOfBrandAsync(long brandId, long userId = Owner)
    {
        var data = await ExecuteAsync(ListByBrand,
            new Dictionary<string, object?> { ["skip"] = 0, ["take"] = 50, ["brandId"] = brandId }, userId);
        var campaigns = data.GetProperty("campaigns");
        var items = campaigns.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(items.Count, campaigns.GetProperty("totalCount").GetInt32());
        return items;
    }

    private static string? Text(JsonElement element, string property) =>
        element.GetProperty(property).ValueKind == JsonValueKind.Null ? null : element.GetProperty(property).GetString();

    // ---------- brandId filter ----------

    [Fact]
    public async Task Campaigns_FilteredByBrand_ShouldReturnOnlyTheCampaignsOfThatBrandAndOwner()
    {
        var items = await CampaignsOfBrandAsync(_brandA);

        Assert.Equal(new[] { "a-1", "a-2" }, items.Select(i => Text(i, "slug")).OrderBy(s => s));
        Assert.All(items, i => Assert.Equal(_brandA, i.GetProperty("brandId").GetInt64()));
    }

    [Fact]
    public async Task Campaigns_FilteredByAnotherBrand_ShouldReturnOnlyItsCampaigns()
    {
        var items = await CampaignsOfBrandAsync(_brandB);

        Assert.Equal("b-1", Text(Assert.Single(items), "slug"));
    }

    [Fact]
    public async Task Campaigns_FilteredByABrandOfAnotherOwner_ShouldBeEmpty()
    {
        Assert.Empty(await CampaignsOfBrandAsync(_foreignBrand));
    }

    [Fact]
    public async Task Campaigns_FilteredByBrand_ShouldNotLeakCampaignsOfAnotherOwnerWithTheSameBrandId()
    {
        var ofOtherOwner = await CampaignsOfBrandAsync(_brandA, OtherOwner);

        Assert.Equal("alheia-a", Text(Assert.Single(ofOtherOwner), "slug"));
    }

    [Fact]
    public async Task Campaigns_WithoutFilter_ShouldReturnEveryCampaignOfTheOwner()
    {
        var data = await ExecuteAsync("query { campaigns(take: 50) { totalCount } }", new Dictionary<string, object?>());

        Assert.Equal(5, data.GetProperty("campaigns").GetProperty("totalCount").GetInt32());
    }

    // ---------- logoImageUrl = brand logo (feature 015) ----------

    [Fact]
    public async Task LogoImageUrl_ShouldBeTheBrandLogo_EvenWithALegacyLogoStored()
    {
        var items = await CampaignsOfBrandAsync(_brandA);

        Assert.All(items, i => Assert.Equal(Cdn + "campaigns/1/brand-a.png", Text(i, "logoImageUrl")));
        Assert.All(items, i => Assert.Null(Text(i, "logoImage")));
    }

    [Fact]
    public async Task LogoImageUrl_ShouldBeNull_WhenTheBrandHasNoLogo_EvenWithALegacyLogoStored()
    {
        var item = Assert.Single(await CampaignsOfBrandAsync(_brandWithoutLogo));

        Assert.Null(Text(item, "logoImageUrl"));
    }

    [Fact]
    public async Task LogoImageUrl_ShouldBeNull_ForALegacyCampaignWithoutBrand()
    {
        var data = await ExecuteAsync("""
            query { campaigns(take: 50, where: { slug: { eq: "legado" } }) { items { logoImageUrl } } }
            """, new Dictionary<string, object?>());

        var item = Assert.Single(data.GetProperty("campaigns").GetProperty("items").EnumerateArray().ToList());
        Assert.Null(Text(item, "logoImageUrl"));
    }

    [Fact]
    public async Task CampaignById_ShouldExposeTheBrandLogo_AndNotTheLegacyOne()
    {
        long id;
        using (var scope = _provider.CreateScope())
            id = scope.ServiceProvider.GetRequiredService<ViraltContext>().Campaigns.Single(c => c.Slug == "a-1").CampaignId;

        var data = await ExecuteAsync("query($id: Long!) { campaignById(id: $id) { logoImageUrl } }",
            new Dictionary<string, object?> { ["id"] = id });

        var item = data.GetProperty("campaignById")[0];
        Assert.Equal(Cdn + "campaigns/1/brand-a.png", Text(item, "logoImageUrl"));
        Assert.DoesNotContain("legacy", item.GetRawText());
    }
}
