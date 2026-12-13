using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Moq;
using Viralt.API.Controllers;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.Domain.Validators;
using Viralt.DTO.Billing;
using Viralt.DTO.Brand;
using Viralt.DTO.Campaign;
using Viralt.DTO.Domain;
using Viralt.DTO.Settings;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.API.Controllers;

/// <summary>
/// T016 (feature 014, contracts/api-brands.md) — HTTP answers of <see cref="BrandController"/> over the
/// real <see cref="BrandService"/> with mocked repositories: status codes and the JSON of the error
/// bodies <c>{ sucesso:false, mensagem, erros, code? }</c>, including the 409 <c>BRAND_PROFILE_IN_USE</c>
/// with <c>campaigns: [{ campaignId, title }]</c>.
/// </summary>
public class BrandControllerTests
{
    private const long UserA = 7;
    private const long UserB = 8;
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private readonly Mock<IBrandRepository<Brand>> _repo = new();
    private readonly Mock<IBrandProfileRepository<BrandProfile>> _profileRepo = new();
    private readonly Mock<IUserRepository<User>> _userRepo = new();
    private readonly Mock<IImageAppService> _image = new();
    private readonly Mock<ICampaignImageCleanupService> _cleanup = new();
    private readonly List<(long CampaignId, string CampaignTitle, int EntryType, bool UseBrandProfile, string TargetUrl)> _entries = new();
    private PlanDefinition _plan = PlanCatalog.Enterprise;

    public BrandControllerTests()
    {
        _userRepo.Setup(r => r.GetByIdAsync(It.IsAny<long>()))
            .ReturnsAsync((long id) => new User { UserId = id, EmailConfirmedAt = new DateTime(2026, 1, 1) });
        _repo.Setup(r => r.Insert(It.IsAny<Brand>())).Returns((Brand b) => { b.BrandId = 100; return b; });
        _repo.Setup(r => r.Update(It.IsAny<Brand>())).Returns((Brand b) => b);
        _repo.Setup(r => r.ListEntryTargets(It.IsAny<long>())).Returns(() => _entries);
        _repo.Setup(r => r.CountCampaignsByUser(It.IsAny<long>())).Returns(new Dictionary<long, int>());
        _profileRepo.Setup(r => r.ReplaceForBrand(It.IsAny<long>(), It.IsAny<IEnumerable<BrandProfile>>()))
            .Returns((long _, IEnumerable<BrandProfile> p) => p.ToList());
    }

    private BrandController Controller(long userId)
    {
        var service = new BrandService(_repo.Object, _profileRepo.Object, _userRepo.Object, _image.Object, _cleanup.Object,
            new BrandValidator(), TestPlans.Limits(_plan, new Mock<ICampaignRepository<Campaign>>().Object, _repo.Object));
        return new BrandController(service)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("sub", userId.ToString()) }, "Bearer"))
                }
            }
        };
    }

    private Brand Existing(long brandId = 10, long userId = UserA, params (BrandNetwork Network, string Url)[] profiles)
    {
        var brand = new Brand { BrandId = brandId, UserId = userId, Name = "Marca", Slug = "marca", WebsiteUrl = "https://marca.com.br" };
        foreach (var (network, url) in profiles)
            brand.Profiles.Add(new BrandProfile { BrandId = brandId, Network = (int)network, Url = url });
        _repo.Setup(r => r.GetByIdAndUser(brandId, userId)).Returns(brand);
        _repo.Setup(r => r.GetById(brandId)).Returns(brand);
        return brand;
    }

    private static BrandSaveInfo Save(long brandId = 0, string name = "Marca", params BrandProfileInfo[] profiles) =>
        new() { BrandId = brandId, Name = name, WebsiteUrl = "https://marca.com.br", Profiles = profiles.ToList() };

    private static (int Status, JsonElement Body) Read(IActionResult result)
    {
        var obj = Assert.IsAssignableFrom<ObjectResult>(result);
        var json = JsonSerializer.Serialize(obj.Value, obj.Value!.GetType(), Web);
        return (obj.StatusCode ?? 200, JsonDocument.Parse(json).RootElement.Clone());
    }

    private static void AssertError(JsonElement body, string code)
    {
        Assert.False(body.GetProperty("sucesso").GetBoolean());
        Assert.False(string.IsNullOrEmpty(body.GetProperty("mensagem").GetString()));
        Assert.Equal(JsonValueKind.Array, body.GetProperty("erros").ValueKind);
        if (code == null)
            Assert.False(body.TryGetProperty("code", out var c) && c.ValueKind == JsonValueKind.String);
        else
            Assert.Equal(code, body.GetProperty("code").GetString());
    }

    [Fact]
    public void Controller_ShouldRequireAuthentication()
    {
        Assert.NotEmpty(typeof(BrandController).GetCustomAttributes(typeof(AuthorizeAttribute), true));
    }

    // ---------------------------------------------------------------- 404

    [Fact]
    public void Get_ShouldAnswer404BrandNotFound_ForBrandOfAnotherOwner()
    {
        Existing(userId: UserB);

        var (status, body) = Read(Controller(UserA).Get(10));

        Assert.Equal(StatusCodes.Status404NotFound, status);
        AssertError(body, BrandCodes.BRAND_NOT_FOUND);
        Assert.Equal(BrandService.MSG_BRAND_NOT_FOUND, body.GetProperty("mensagem").GetString());
        Assert.Equal(0, body.GetProperty("erros").GetArrayLength());
    }

    [Fact]
    public void Update_ShouldAnswer404BrandNotFound_ForBrandOfAnotherOwner()
    {
        Existing(userId: UserB);

        var (status, body) = Read(Controller(UserA).Update(Save(10)));

        Assert.Equal(StatusCodes.Status404NotFound, status);
        AssertError(body, BrandCodes.BRAND_NOT_FOUND);
    }

    [Fact]
    public void Delete_ShouldAnswer404BrandNotFound_ForBrandOfAnotherOwner()
    {
        Existing(userId: UserB);

        var (status, body) = Read(Controller(UserA).Delete(10));

        Assert.Equal(StatusCodes.Status404NotFound, status);
        AssertError(body, BrandCodes.BRAND_NOT_FOUND);
        _repo.Verify(r => r.Delete(It.IsAny<long>()), Times.Never);
    }

    // ---------------------------------------------------------------- 200

    [Fact]
    public void Get_ShouldAnswer200WithBrand_ForOwner()
    {
        Existing(profiles: new[] { (BrandNetwork.X, "https://x.com/marca") });
        _repo.Setup(r => r.CountCampaigns(10)).Returns(2);

        var (status, body) = Read(Controller(UserA).Get(10));

        Assert.Equal(200, status);
        Assert.True(body.GetProperty("sucesso").GetBoolean());
        var brand = body.GetProperty("brand");
        Assert.Equal(10, brand.GetProperty("brandId").GetInt64());
        Assert.Equal(2, brand.GetProperty("campaignCount").GetInt32());
        Assert.Equal("https://x.com/marca", brand.GetProperty("profiles")[0].GetProperty("url").GetString());
        Assert.False(brand.TryGetProperty("userId", out _));
        Assert.False(brand.TryGetProperty("primaryColor", out _));
        Assert.False(brand.TryGetProperty("customDomain", out _));
    }

    [Theory]
    [InlineData(PlanCatalog.FREE, 1)]
    [InlineData(PlanCatalog.BASIC, 3)]
    [InlineData(PlanCatalog.BUSINESS, 10)]
    public void List_ShouldAnswer200WithCountAndMaxOfThePlan(string planKey, int max)
    {
        _plan = PlanCatalog.Get(planKey);
        _repo.Setup(r => r.ListByUser(UserA)).Returns(new[] { new Brand { BrandId = 1, UserId = UserA, Name = "A", Slug = "a" } });

        var (status, body) = Read(Controller(UserA).List());

        Assert.Equal(200, status);
        Assert.Equal(1, body.GetProperty("count").GetInt32());
        Assert.Equal(max, body.GetProperty("max").GetInt32());
        Assert.Equal(1, body.GetProperty("brands").GetArrayLength());
    }

    [Fact]
    public void List_ShouldAnswerMaxNull_WhenPlanIsUnlimited()
    {
        _plan = PlanCatalog.Enterprise;
        _repo.Setup(r => r.ListByUser(UserA)).Returns(Array.Empty<Brand>());

        var (status, body) = Read(Controller(UserA).List());

        Assert.Equal(200, status);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("max").ValueKind);
    }

    [Fact]
    public void Insert_ShouldAnswer200_AndUseTokenOwner()
    {
        var (status, body) = Read(Controller(UserA).Insert(Save()));

        Assert.Equal(200, status);
        Assert.Equal(100, body.GetProperty("brand").GetProperty("brandId").GetInt64());
        _repo.Verify(r => r.Insert(It.Is<Brand>(b => b.UserId == UserA)), Times.Once);
    }

    [Fact]
    public void Delete_ShouldAnswer200_WhenBrandHasNoCampaigns()
    {
        Existing();

        var (status, body) = Read(Controller(UserA).Delete(10));

        Assert.Equal(200, status);
        Assert.True(body.GetProperty("sucesso").GetBoolean());
        Assert.Equal(BrandController.MSG_BRAND_DELETED, body.GetProperty("mensagem").GetString());
        _repo.Verify(r => r.Delete(10), Times.Once);
    }

    [Fact]
    public void Networks_ShouldAnswer200WithCatalog()
    {
        var (status, body) = Read(Controller(UserA).Networks());

        Assert.Equal(200, status);
        var networks = body.GetProperty("networks");
        Assert.Equal(28, networks.GetArrayLength());
        var x = networks.EnumerateArray().Single(n => n.GetProperty("network").GetInt32() == (int)BrandNetwork.X);
        Assert.Equal("X", x.GetProperty("name").GetString());
        Assert.True(x.GetProperty("contentUrlHasProfile").GetBoolean());
        Assert.Contains("twitter.com", x.GetProperty("domains").EnumerateArray().Select(d => d.GetString()));
        Assert.Equal(new[] { (int)EntryActionType.X }, x.GetProperty("entryTypes").EnumerateArray().Select(e => e.GetInt32()));
    }

    // ---------------------------------------------------------------- 400 / 403

    [Fact]
    public void Insert_ShouldAnswer403EmailNotConfirmed()
    {
        _userRepo.Setup(r => r.GetByIdAsync(UserA)).ReturnsAsync(new User { UserId = UserA });

        var (status, body) = Read(Controller(UserA).Insert(Save()));

        Assert.Equal(StatusCodes.Status403Forbidden, status);
        AssertError(body, CampaignCodes.EMAIL_NOT_CONFIRMED);
    }

    [Fact]
    public void Insert_ShouldAnswer403PlanLimitReached_WhenFreePlanAlreadyHasOneBrand()
    {
        _plan = PlanCatalog.Free;
        _repo.Setup(r => r.CountByUser(UserA)).Returns(1);

        var (status, body) = Read(Controller(UserA).Insert(Save()));

        Assert.Equal(StatusCodes.Status403Forbidden, status);
        AssertError(body, BillingCodes.PLAN_LIMIT_REACHED);
        Assert.Equal(PlanLimitKinds.BRANDS, body.GetProperty("limit").GetString());
        Assert.Equal(1, body.GetProperty("current").GetInt32());
        Assert.Equal(1, body.GetProperty("max").GetInt32());
        Assert.Equal(PlanCatalog.BASIC, body.GetProperty("requiredPlan").GetString());
        _repo.Verify(r => r.Insert(It.IsAny<Brand>()), Times.Never);
    }

    [Fact]
    public void Insert_ShouldAnswer400WithErrorsAndNoCode_ForFieldValidation()
    {
        var (status, body) = Read(Controller(UserA).Insert(Save(name: " ")));

        Assert.Equal(StatusCodes.Status400BadRequest, status);
        AssertError(body, null);
        Assert.Equal(BrandService.MSG_INVALID_BRAND, body.GetProperty("mensagem").GetString());
        Assert.Contains(BrandValidator.MSG_NAME_REQUIRED, body.GetProperty("erros").EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public void Insert_ShouldAnswer400InvalidBrandProfile_ForProfileOutOfTheNetworkDomain()
    {
        var dto = Save(profiles: new BrandProfileInfo { Network = (int)BrandNetwork.TikTok, Url = "https://www.youtube.com/@marca" });

        var (status, body) = Read(Controller(UserA).Insert(dto));

        Assert.Equal(StatusCodes.Status400BadRequest, status);
        AssertError(body, BrandCodes.INVALID_BRAND_PROFILE);
        Assert.Contains(string.Format(BrandValidator.MSG_PROFILE_URL_INVALID, "TikTok"),
            body.GetProperty("erros").EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public void Insert_ShouldAnswer400_ForLogoOfAnotherAccount()
    {
        var dto = Save();
        dto.LogoImage = "campaigns/8/0123456789abcdef0123456789abcdef.png";

        var (status, body) = Read(Controller(UserA).Insert(dto));

        Assert.Equal(StatusCodes.Status400BadRequest, status);
        AssertError(body, null);
        Assert.Equal(CampaignImageRules.INVALID_IMAGE, body.GetProperty("mensagem").GetString());
        _repo.Verify(r => r.Insert(It.IsAny<Brand>()), Times.Never);
    }

    // ---------------------------------------------------------------- 409

    [Fact]
    public void Update_ShouldAnswer409ProfileInUse_WithCampaigns()
    {
        Existing(profiles: new[] { (BrandNetwork.Instagram, "https://www.instagram.com/marca/") });
        _entries.Add((5, "Verão", (int)EntryActionType.InstagramFollow, true, null));
        _entries.Add((12, "Natal", (int)EntryActionType.InstagramLike, false, "https://www.instagram.com/p/ABC/"));

        var (status, body) = Read(Controller(UserA).Update(Save(10)));

        Assert.Equal(StatusCodes.Status409Conflict, status);
        AssertError(body, BrandCodes.BRAND_PROFILE_IN_USE);
        Assert.Equal(BrandService.MSG_PROFILE_IN_USE, body.GetProperty("mensagem").GetString());
        var campaigns = body.GetProperty("campaigns").EnumerateArray().ToList();
        Assert.Equal(new long[] { 5, 12 }, campaigns.Select(c => c.GetProperty("campaignId").GetInt64()));
        Assert.Equal(new[] { "Verão", "Natal" }, campaigns.Select(c => c.GetProperty("title").GetString()));
        Assert.Equal(new[] { "5: Verão", "12: Natal" }, body.GetProperty("erros").EnumerateArray().Select(e => e.GetString()));
        _repo.Verify(r => r.Update(It.IsAny<Brand>()), Times.Never);
    }

    [Fact]
    public void Delete_ShouldAnswer409HasCampaigns()
    {
        Existing();
        _repo.Setup(r => r.CountCampaigns(10)).Returns(2);

        var (status, body) = Read(Controller(UserA).Delete(10));

        Assert.Equal(StatusCodes.Status409Conflict, status);
        AssertError(body, BrandCodes.BRAND_HAS_CAMPAIGNS);
        Assert.Equal(BrandService.MSG_HAS_CAMPAIGNS, body.GetProperty("mensagem").GetString());
        Assert.False(body.TryGetProperty("campaigns", out _));
        _repo.Verify(r => r.Delete(It.IsAny<long>()), Times.Never);
    }
}
