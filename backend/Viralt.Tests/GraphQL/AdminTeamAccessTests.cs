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
using Viralt.DTO.Access;
using Viralt.GraphQL;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Tests.GraphQL;

/// <summary>
/// T009 (feature 016, US4, research R2/R6) — admin GraphQL scoped by
/// <see cref="IAccessService.ReadableOwnerIds"/> with the real <see cref="AccessService"/>: an account with an
/// unconfirmed e-mail gets the GraphQL error <c>EMAIL_NOT_CONFIRMED</c> (and no data); a team member reads the
/// campaigns of the owner plus its own; someone outside the team sees only its own. Real schema over an
/// in-memory <see cref="ViraltContext"/>.
/// T026 — membership is also checked by <c>ITeamMemberRepository.Exists</c> (role of each campaign):
/// <c>access</c> / <c>owner</c> / <c>createdByUserId</c> per role and <c>where: { userId: { eq } }</c> filters
/// the campaigns of one team owner.
/// </summary>
public class AdminTeamAccessTests : IAsyncLifetime
{
    private const long Owner = 1;
    private const long Member = 2;
    private const long Stranger = 3;
    private const long Unconfirmed = 4;

    private readonly string _databaseName = $"graphql-admin-team-{Guid.NewGuid():N}";
    private readonly Dictionary<long, User> _users = new();
    private const long BrandA = 10;
    private const long BrandB = 11;

    private readonly List<(long Owner, long Member)> _memberships = new() { (Owner, Member) };
    private readonly List<(long BrandId, long Member)> _grants = new() { (BrandA, Member) };
    private ServiceProvider _provider = null!;
    private IRequestExecutor _executor = null!;

    public async Task InitializeAsync()
    {
        foreach (var id in new[] { Owner, Member, Stranger })
            _users[id] = new User { UserId = id, Email = $"u{id}@viralt.test", EmailConfirmedAt = new DateTime(2026, 1, 1) };
        _users[Unconfirmed] = new User { UserId = Unconfirmed, Email = "nao@viralt.test" };

        var userRepo = new Mock<IUserRepository<User>>();
        userRepo.Setup(r => r.GetByIdAsync(It.IsAny<long>())).ReturnsAsync((long id) => _users.GetValueOrDefault(id));
        var memberRepo = new Mock<ITeamMemberRepository<TeamMember>>();
        memberRepo.Setup(r => r.ListOwnerIdsByMember(It.IsAny<long>()))
            .Returns((long member) => _memberships.Where(m => m.Member == member).Select(m => m.Owner).ToList());
        memberRepo.Setup(r => r.Exists(It.IsAny<long>(), It.IsAny<long>()))
            .Returns((long owner, long member) => _memberships.Contains((owner, member)));
        var permissionRepo = new Mock<IBrandWritePermissionRepository<BrandWritePermission>>();
        permissionRepo.Setup(r => r.Exists(It.IsAny<long>(), It.IsAny<long>()))
            .Returns((long brandId, long member) => _grants.Contains((brandId, member)));
        var cache = new MemoryCache(new MemoryCacheOptions());

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthorizationCore();
        services.AddDbContext<ViraltContext>(o => o.UseInMemoryDatabase(_databaseName));
        services.AddSingleton(Mock.Of<IImageAppService>());
        services.AddScoped<IAccessService>(_ => new AccessService(
            Mock.Of<IBrandRepository<Brand>>(), Mock.Of<ICampaignRepository<Campaign>>(), memberRepo.Object,
            permissionRepo.Object, userRepo.Object, cache));
        services.AddViraltGraphQL();
        _provider = services.BuildServiceProvider();
        _executor = await _provider.GetRequestExecutorAsync();

        using var scope = _provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ViraltContext>();
        Campaign NewCampaign(long userId, string slug, long? brandId = null, long? createdBy = null) => new()
            { UserId = userId, Title = slug, Slug = slug, Status = 2, IsPublished = true, BrandId = brandId, CreatedByUserId = createdBy };
        context.Campaigns.AddRange(
            NewCampaign(Owner, "dono-1", BrandA, Member), NewCampaign(Owner, "dono-2", BrandB, Owner),
            NewCampaign(Member, "membro-1"),
            NewCampaign(Stranger, "alheia-1"),
            NewCampaign(Unconfirmed, "pendente-1"));
        context.SaveChanges();
    }

    public async Task DisposeAsync() => await _provider.DisposeAsync();

    private async Task<JsonElement> ExecuteAsync(string query, long userId)
    {
        var request = OperationRequestBuilder.New()
            .SetDocument(query)
            .SetGlobalState(nameof(ClaimsPrincipal),
                new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("sub", userId.ToString()) }, "Test")))
            .Build();
        var result = await _executor.ExecuteAsync(request);
        return JsonDocument.Parse(result.ToJson()).RootElement;
    }

    private async Task<List<string>> SlugsAsync(long userId)
    {
        var root = await ExecuteAsync("query { campaigns(take: 50) { items { slug } } }", userId);
        Assert.False(root.TryGetProperty("errors", out var errors), errors.ToString());
        return root.GetProperty("data").GetProperty("campaigns").GetProperty("items").EnumerateArray()
            .Select(i => i.GetProperty("slug").GetString()!).OrderBy(s => s).ToList();
    }

    [Fact]
    public async Task Campaigns_ShouldIncludeTheOwnerCampaigns_ForATeamMember()
    {
        Assert.Equal(new[] { "dono-1", "dono-2", "membro-1" }, await SlugsAsync(Member));
    }

    [Fact]
    public async Task Campaigns_ShouldBeOnlyTheOwnOnes_OutsideTheTeam()
    {
        Assert.Equal(new[] { "alheia-1" }, await SlugsAsync(Stranger));
        Assert.Equal(new[] { "dono-1", "dono-2" }, await SlugsAsync(Owner));
    }

    [Theory]
    [InlineData("query { campaigns(take: 50) { items { slug } } }")]
    [InlineData("query { campaignById(id: 5) { slug } }")]
    [InlineData("query { dashboardAnalytics { activeCampaigns } }")]
    public async Task AdminQueries_ShouldAnswerEmailNotConfirmed_ForAnUnconfirmedAccount(string query)
    {
        var root = await ExecuteAsync(query, Unconfirmed);

        Assert.True(root.TryGetProperty("errors", out var errors), root.ToString());
        Assert.Contains(errors.EnumerateArray(), e =>
            e.TryGetProperty("extensions", out var ext) && ext.TryGetProperty("code", out var code)
            && code.GetString() == AccessCodes.EMAIL_NOT_CONFIRMED);
        Assert.DoesNotContain("pendente-1", root.ToString());
    }

    [Fact]
    public async Task LeavingTheTeam_ShouldRemoveTheOwnerCampaigns_OnTheNextRequest()
    {
        _memberships.Clear();

        Assert.Equal(new[] { "membro-1" }, await SlugsAsync(Member));
    }

    // ---------- T026: access / owner / createdByUserId / userId filter ----------

    private async Task<Dictionary<string, JsonElement>> CampaignsWithAccessAsync(long userId, string where = "")
    {
        var root = await ExecuteAsync(
            $"query {{ campaigns(take: 50{where}) {{ items {{ slug createdByUserId owner {{ userId name }} access {{ role canWrite canViewPersonalData }} }} }} }}",
            userId);
        Assert.False(root.TryGetProperty("errors", out var errors), errors.ToString());
        return root.GetProperty("data").GetProperty("campaigns").GetProperty("items").EnumerateArray()
            .ToDictionary(i => i.GetProperty("slug").GetString()!, i => i.Clone());
    }

    [Fact]
    public async Task Access_ShouldBeWriterOnTheBrandWithPermission_AndReaderOnTheOther_ForAMember()
    {
        var items = await CampaignsWithAccessAsync(Member);

        var a = items["dono-1"].GetProperty("access");
        Assert.Equal(AccessRoles.WRITER, a.GetProperty("role").GetString());
        Assert.True(a.GetProperty("canWrite").GetBoolean());
        Assert.True(a.GetProperty("canViewPersonalData").GetBoolean());

        var b = items["dono-2"].GetProperty("access");
        Assert.Equal(AccessRoles.READER, b.GetProperty("role").GetString());
        Assert.False(b.GetProperty("canWrite").GetBoolean());
        Assert.False(b.GetProperty("canViewPersonalData").GetBoolean());

        Assert.Equal(AccessRoles.OWNER, items["membro-1"].GetProperty("access").GetProperty("role").GetString());
    }

    [Fact]
    public async Task Owner_ShouldBeTheTeamOwner_AndCreatedByTheMember_OnACampaignCreatedByAWriter()
    {
        var item = (await CampaignsWithAccessAsync(Member))["dono-1"];

        Assert.Equal(Owner, item.GetProperty("owner").GetProperty("userId").GetInt64());
        Assert.Equal(Member, item.GetProperty("createdByUserId").GetInt64());
    }

    [Fact]
    public async Task Access_ShouldBeReader_WhenThePermissionIsRemoved_OnTheNextRequest()
    {
        _grants.Clear();

        var a = (await CampaignsWithAccessAsync(Member))["dono-1"].GetProperty("access");

        Assert.Equal(AccessRoles.READER, a.GetProperty("role").GetString());
        Assert.False(a.GetProperty("canWrite").GetBoolean());
    }

    [Fact]
    public async Task Access_ShouldBeOwner_ForTheOwner()
    {
        var items = await CampaignsWithAccessAsync(Owner);

        Assert.All(items.Values, i => Assert.Equal(AccessRoles.OWNER, i.GetProperty("access").GetProperty("role").GetString()));
    }

    [Fact]
    public async Task UserIdFilter_ShouldReturnOnlyTheCampaignsOfThatOwner_ForAMember()
    {
        var items = await CampaignsWithAccessAsync(Member, $", where: {{ userId: {{ eq: {Owner} }} }}");

        Assert.Equal(new[] { "dono-1", "dono-2" }, items.Keys.OrderBy(k => k));
    }

    [Fact]
    public async Task UserIdFilter_ShouldNotRevealCampaignsOutsideTheTeam()
    {
        var items = await CampaignsWithAccessAsync(Member, $", where: {{ userId: {{ eq: {Stranger} }} }}");

        Assert.Empty(items);
    }

    [Fact]
    public async Task CampaignById_ShouldBeEmpty_OutsideTheTeam()
    {
        int ownerCampaignId;
        using (var scope = _provider.CreateScope())
            ownerCampaignId = (int)scope.ServiceProvider.GetRequiredService<ViraltContext>().Campaigns.First(c => c.Slug == "dono-1").CampaignId;

        var root = await ExecuteAsync($"query {{ campaignById(id: {ownerCampaignId}) {{ slug }} }}", Stranger);

        Assert.DoesNotContain("dono-1", root.ToString());
    }
}
