using System.Security.Claims;
using System.Text.Json;
using HotChocolate;
using HotChocolate.Execution;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.DTO.Billing;
using Viralt.GraphQL;
using Viralt.GraphQL.Types;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;
using Viralt.Infra.Repository;

namespace Viralt.Tests.GraphQL;

/// <summary>
/// T015 (feature 017, FR-013, research R5) — <see cref="CampaignBadgeExtension"/>: <c>showViraltBadge</c> on the
/// public <c>campaign(slug)</c> and on the admin campaigns follows the effective plan of the campaign owner
/// (Gratuito → true; paid → false; paid with the tolerance over → true), loaded in one batch per request by
/// <see cref="ViraltBadgeByCampaignDataLoader"/>. Real schema + real <see cref="PlanService"/> over an in-memory
/// <see cref="ViraltContext"/>.
/// </summary>
public class CampaignBadgeExtensionTests : IAsyncLifetime
{
    private const long FreeOwner = 1;
    private const long BasicOwner = 2;
    private const long ExpiredOwner = 3;
    private const long EnterpriseOwner = 4;

    private readonly string _databaseName = $"graphql-badge-{Guid.NewGuid():N}";
    private ServiceProvider _provider = null!;
    private IRequestExecutor _executor = null!;
    private int _planBatches;

    public async Task InitializeAsync()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthorizationCore();
        services.AddDbContext<ViraltContext>(o => o.UseInMemoryDatabase(_databaseName));
        services.AddSingleton(Mock.Of<IImageAppService>());
        services.AddSingleton<IMemoryCache>(new MemoryCache(new MemoryCacheOptions()));
        services.AddScoped<IUserRepository<User>>(sp => new UserRepository(sp.GetRequiredService<ViraltContext>()));
        services.AddScoped<IPlanService>(sp => new CountingPlanService(
            new PlanService(sp.GetRequiredService<IUserRepository<User>>(), sp.GetRequiredService<IMemoryCache>()),
            () => _planBatches++));
        services.AddScoped<IAccessService>(sp => new AccessService(
            Mock.Of<IBrandRepository<Brand>>(), Mock.Of<ICampaignRepository<Campaign>>(),
            Mock.Of<ITeamMemberRepository<TeamMember>>(), Mock.Of<IBrandWritePermissionRepository<BrandWritePermission>>(),
            sp.GetRequiredService<IUserRepository<User>>(), sp.GetRequiredService<IMemoryCache>(),
            sp.GetRequiredService<IPlanService>()));
        services.AddViraltGraphQL();
        _provider = services.BuildServiceProvider();
        _executor = await _provider.GetRequestExecutorAsync();

        using var scope = _provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ViraltContext>();
        var now = DateTime.UtcNow;
        User NewUser(long id, string plan, DateTime? renewsAt) => new()
        {
            UserId = id, Name = $"Dono {id}", Email = $"u{id}@viralt.test", PasswordHash = "x", IsActive = true,
            EmailConfirmedAt = new DateTime(2026, 1, 1), PlanKey = plan, PlanRenewsAt = renewsAt, CreatedAt = new DateTime(2026, 1, 1)
        };
        context.Users.AddRange(
            NewUser(FreeOwner, PlanCatalog.FREE, null),
            NewUser(BasicOwner, PlanCatalog.BASIC, now.AddDays(10)),
            NewUser(ExpiredOwner, PlanCatalog.BUSINESS, now.AddDays(-30)), // tolerance over → Gratuito
            NewUser(EnterpriseOwner, PlanCatalog.ENTERPRISE, now.AddDays(-2))); // inside the tolerance
        Campaign NewCampaign(long owner, string slug) => new()
            { UserId = owner, Title = slug, Slug = slug, Status = 2, IsPublished = true };
        context.Campaigns.AddRange(
            NewCampaign(FreeOwner, "gratuita"),
            NewCampaign(BasicOwner, "basica"),
            NewCampaign(BasicOwner, "basica-2"),
            NewCampaign(ExpiredOwner, "vencida"),
            NewCampaign(EnterpriseOwner, "enterprise"));
        context.SaveChanges();
    }

    public async Task DisposeAsync() => await _provider.DisposeAsync();

    private async Task<JsonElement> ExecuteAsync(string query, long? userId = null)
    {
        var builder = OperationRequestBuilder.New().SetDocument(query);
        if (userId is long id)
            builder.SetGlobalState(nameof(ClaimsPrincipal),
                new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("sub", id.ToString()) }, "Test")));
        var result = await _executor.ExecuteAsync(builder.Build());
        var json = JsonDocument.Parse(result.ToJson()).RootElement;
        Assert.False(json.TryGetProperty("errors", out var errors), errors.ToString());
        return json.GetProperty("data");
    }

    private async Task<bool> PublicBadgeAsync(string slug)
    {
        var data = await ExecuteAsync($$"""{ campaign(slug: "{{slug}}") { showViraltBadge } }""");
        return data.GetProperty("campaign")[0].GetProperty("showViraltBadge").GetBoolean();
    }

    [Theory]
    [InlineData("gratuita", true)]
    [InlineData("basica", false)]
    [InlineData("vencida", true)]
    [InlineData("enterprise", false)]
    public async Task PublicCampaign_ShouldShowTheBadge_OnlyWhenTheOwnerPlanHasIt(string slug, bool expected)
    {
        Assert.Equal(expected, await PublicBadgeAsync(slug));
    }

    [Fact]
    public async Task PublicCampaign_ShouldFollowAPlanChange_AfterTheCacheIsInvalidated()
    {
        Assert.False(await PublicBadgeAsync("basica"));

        using (var scope = _provider.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<ViraltContext>();
            var user = context.Users.Single(u => u.UserId == BasicOwner);
            user.PlanKey = PlanCatalog.FREE;
            user.PlanRenewsAt = null;
            context.SaveChanges();
            scope.ServiceProvider.GetRequiredService<IPlanService>().Invalidate(BasicOwner);
        }

        Assert.True(await PublicBadgeAsync("basica"));
    }

    [Fact]
    public async Task AdminCampaigns_ShouldExposeTheBadge_LoadingThePlansInOneBatch()
    {
        var data = await ExecuteAsync("query { campaigns(take: 50) { items { slug showViraltBadge } } }", BasicOwner);

        var items = data.GetProperty("campaigns").GetProperty("items").EnumerateArray()
            .ToDictionary(i => i.GetProperty("slug").GetString()!, i => i.GetProperty("showViraltBadge").GetBoolean());
        Assert.Equal(new Dictionary<string, bool> { ["basica"] = false, ["basica-2"] = false }, items);
        Assert.Equal(1, _planBatches);
    }

    [Fact]
    public async Task AdminCampaigns_ShouldShowTheBadge_ForAFreeOwner()
    {
        var data = await ExecuteAsync("query { campaigns(take: 50) { items { slug showViraltBadge } } }", FreeOwner);

        var item = Assert.Single(data.GetProperty("campaigns").GetProperty("items").EnumerateArray());
        Assert.True(item.GetProperty("showViraltBadge").GetBoolean());
    }

    /// <summary>Real plan service that counts the batch reads (<see cref="IPlanService.GetEffectivePlansAsync"/>).</summary>
    private sealed class CountingPlanService : IPlanService
    {
        private readonly IPlanService _inner;
        private readonly Action _onBatch;

        public CountingPlanService(IPlanService inner, Action onBatch)
        {
            _inner = inner;
            _onBatch = onBatch;
        }

        public PlanDefinition GetEffectivePlan(long userId) => _inner.GetEffectivePlan(userId);

        public Task<PlanDefinition> GetEffectivePlanAsync(long userId) => _inner.GetEffectivePlanAsync(userId);

        public Task<IReadOnlyDictionary<long, PlanDefinition>> GetEffectivePlansAsync(IReadOnlyCollection<long> userIds)
        {
            _onBatch();
            return _inner.GetEffectivePlansAsync(userIds);
        }

        public void Invalidate(long userId) => _inner.Invalidate(userId);
    }
}
