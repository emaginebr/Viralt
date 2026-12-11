using System.Security.Claims;
using System.Text.Json;
using HotChocolate;
using HotChocolate.Execution;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Viralt.Domain.Models;
using Viralt.DTO.Brand;
using Viralt.GraphQL;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.AppServices;

namespace Viralt.Tests.GraphQL;

/// <summary>
/// Cost analysis (HC0047) of the real panel and public queries (frontend campaignService.ts /
/// publicService.ts). The real schema (<see cref="GraphQLServiceExtensions.AddViraltGraphQL"/>) runs over
/// an in-memory <see cref="ViraltContext"/>; each query is executed with <c>ReportCost()</c> and must not
/// fail with HC0047 and must stay well below the configured limits (at most half of them).
/// </summary>
public class GraphQLCostTests : IAsyncLifetime
{
    private const long UserId = 1;

    private const string CampaignFields = """
        campaignId title description startTime endTime status nameRequired emailRequired phoneRequired
        minAge bgImage topImage youtubeUrl customCss minEntry slug timezone maxEntriesPerUser winnerCount
        isPublished themePrimaryColor themeSecondaryColor themeBgColor themeFont logoImage termsUrl
        redirectUrl welcomeEmailEnabled blockVpn requireEmailVerification entryType totalEntries
        totalParticipants viewCount gaTrackingId fbPixelId tiktokPixelId gtmId brandId language
        logoImageUrl topImageUrl bgImageUrl bgImageMode bgOverlay
        brand { brandId name logoImageUrl websiteUrl contactEmail profiles { network url label } }
        """;

    private const string EntryFields = """
        entryId campaignId entryType title entries daily mandatory unlockAfterPoints sortOrder targetUrl
        icon entryLabel instructions eventStartAt eventEndAt referralLimit minPreviousCampaigns surveyData
        minMentions useBrandProfile
        """;

    private const string PrizeFields = """
        prizeId campaignId title description image imageUrl quantity prizeType sortOrder minEntriesRequired
        """;

    private readonly string _databaseName = $"graphql-cost-{Guid.NewGuid():N}";
    private ServiceProvider _provider = null!;
    private IRequestExecutor _executor = null!;

    public async Task InitializeAsync()
    {
        var images = new Mock<IImageAppService>();
        images.Setup(i => i.GetImageUrl(It.IsAny<string>()))
            .Returns<string>(key => string.IsNullOrEmpty(key) ? null : "https://cdn.viralt.test/" + key);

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
        var brand = new Brand
        {
            UserId = UserId, Name = "Pontua", Slug = "pontua", WebsiteUrl = "https://pontua.app",
            CreatedAt = new DateTime(2026, 12, 1),
            Profiles = new List<BrandProfile>
            {
                new() { Network = (int)BrandNetwork.Instagram, Url = "https://www.instagram.com/pontua/", CreatedAt = new DateTime(2026, 12, 1) }
            }
        };
        context.Brands.Add(brand);
        context.SaveChanges();

        for (var i = 1; i <= 50; i++)
            context.Campaigns.Add(new Campaign
            {
                UserId = UserId, Title = $"Campanha {i}", Slug = $"campanha-{i}", Status = 2, IsPublished = true,
                BrandId = brand.BrandId
            });
        context.SaveChanges();
    }

    private static ClaimsPrincipal Organizer() =>
        new(new ClaimsIdentity(new[] { new Claim("sub", UserId.ToString()) }, "Test"));

    private async Task<(JsonElement Root, double FieldCost, double TypeCost)> ExecuteAsync(
        string query, IReadOnlyDictionary<string, object?> variables, bool authenticated)
    {
        var builder = OperationRequestBuilder.New()
            .SetDocument(query)
            .SetVariableValues(variables)
            .ReportCost();
        if (authenticated)
            builder.SetGlobalState(nameof(ClaimsPrincipal), Organizer());

        var result = await _executor.ExecuteAsync(builder.Build());
        var root = JsonDocument.Parse(result.ToJson()).RootElement;
        Assert.False(root.TryGetProperty("errors", out var errors), errors.ToString());

        var cost = root.GetProperty("extensions").GetProperty("operationCost");
        return (root, cost.GetProperty("fieldCost").GetDouble(), cost.GetProperty("typeCost").GetDouble());
    }

    private static void AssertWellBelowTheLimits(double fieldCost, double typeCost)
    {
        Assert.True(fieldCost <= GraphQLServiceExtensions.MaxFieldCost / 2,
            $"fieldCost {fieldCost} > {GraphQLServiceExtensions.MaxFieldCost / 2}");
        Assert.True(typeCost <= GraphQLServiceExtensions.MaxTypeCost / 2,
            $"typeCost {typeCost} > {GraphQLServiceExtensions.MaxTypeCost / 2}");
    }

    [Fact]
    public void CostLimits_ShouldBeRaisedAboveTheDefaults()
    {
        var options = _executor.GetCostOptions();

        Assert.True(options.EnforceCostLimits);
        Assert.Equal(GraphQLServiceExtensions.MaxFieldCost, options.MaxFieldCost);
        Assert.Equal(GraphQLServiceExtensions.MaxTypeCost, options.MaxTypeCost);
        Assert.True(options.MaxFieldCost >= 5000);
    }

    [Fact]
    public async Task AdminCampaignList_WithBrandAndProfiles_Take50_ShouldNotExceedTheCost()
    {
        var query = $$"""
            query ListCampaigns($skip: Int!, $take: Int!) {
              campaigns(skip: $skip, take: $take) { items { {{CampaignFields}} } totalCount }
            }
            """;

        var (root, fieldCost, typeCost) = await ExecuteAsync(query,
            new Dictionary<string, object?> { ["skip"] = 0, ["take"] = 50 }, authenticated: true);

        var campaigns = root.GetProperty("data").GetProperty("campaigns");
        Assert.Equal(50, campaigns.GetProperty("items").GetArrayLength());
        Assert.Equal("Pontua", campaigns.GetProperty("items")[0].GetProperty("brand").GetProperty("name").GetString());
        Assert.True(fieldCost > 1000, $"fieldCost {fieldCost}: the list must reproduce the production case");
        AssertWellBelowTheLimits(fieldCost, typeCost);
    }

    [Fact]
    public async Task AdminCampaignById_WithEntriesPrizesAndBrand_ShouldNotExceedTheCost()
    {
        var query = $$"""
            query GetCampaignById($id: Long!) {
              campaignById(id: $id) {
                {{CampaignFields}}
                campaignEntries { {{EntryFields}} }
                prizes { {{PrizeFields}} }
              }
            }
            """;

        var (_, fieldCost, typeCost) = await ExecuteAsync(query,
            new Dictionary<string, object?> { ["id"] = 1L }, authenticated: true);

        AssertWellBelowTheLimits(fieldCost, typeCost);
    }

    [Fact]
    public async Task PublicCampaign_WithBrandEntriesAndPrizes_ShouldNotExceedTheCost()
    {
        var query = $$"""
            query GetPublicCampaign($slug: String!) {
              campaign(slug: $slug) {
                {{CampaignFields}}
                prizes { {{PrizeFields}} }
                campaignEntries { {{EntryFields}} }
              }
            }
            """;

        var (root, fieldCost, typeCost) = await ExecuteAsync(query,
            new Dictionary<string, object?> { ["slug"] = "campanha-1" }, authenticated: false);

        Assert.Equal(1, root.GetProperty("data").GetProperty("campaign").GetArrayLength());
        AssertWellBelowTheLimits(fieldCost, typeCost);
    }
}
