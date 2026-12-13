using Moq;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.Domain.Validators;
using Viralt.DTO.Billing;
using Viralt.DTO.Brand;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T016 (feature 014, research R6/R7, contracts/api-brands.md) — <see cref="BrandService"/> over mocked
/// repositories and the real <see cref="BrandValidator"/>: ownership (another owner → 404
/// <c>BRAND_NOT_FOUND</c>), limit of the plan (feature 017, 403 <c>PLAN_LIMIT_REACHED</c>, <c>limit: brands</c>),
/// <c>EMAIL_NOT_CONFIRMED</c>, validation, profiles replaced, <c>BRAND_PROFILE_IN_USE</c>,
/// <c>BRAND_HAS_CAMPAIGNS</c>, unique/regenerated slug and logo of another account refused.
/// </summary>
public class BrandServiceTests
{
    private const long UserA = 7;
    private const long UserB = 8;
    private const string OwnLogo = "campaigns/7/0123456789abcdef0123456789abcdef.png";
    private const string OtherOwnLogo = "campaigns/7/fedcba9876543210fedcba9876543210.webp";
    private const string ForeignLogo = "campaigns/8/0123456789abcdef0123456789abcdef.png";

    private readonly Mock<IBrandRepository<Brand>> _repo = new();
    private readonly Mock<IBrandProfileRepository<BrandProfile>> _profileRepo = new();
    private readonly Mock<IUserRepository<User>> _userRepo = new();
    private readonly Mock<IImageAppService> _image = new();
    private readonly Mock<ICampaignImageCleanupService> _cleanup = new();
    private readonly List<(long CampaignId, string CampaignTitle, int EntryType, bool UseBrandProfile, string TargetUrl)> _entries = new();

    public BrandServiceTests()
    {
        _userRepo.Setup(r => r.GetByIdAsync(It.IsAny<long>()))
            .ReturnsAsync((long id) => new User { UserId = id, Email = $"u{id}@viralt.local", EmailConfirmedAt = new DateTime(2026, 1, 1) });
        _repo.Setup(r => r.Insert(It.IsAny<Brand>())).Returns((Brand b) => { b.BrandId = 100; return b; });
        _repo.Setup(r => r.Update(It.IsAny<Brand>())).Returns((Brand b) => b);
        _repo.Setup(r => r.ListEntryTargets(It.IsAny<long>())).Returns(() => _entries);
        _repo.Setup(r => r.CountCampaignsByUser(It.IsAny<long>())).Returns(new Dictionary<long, int>());
        _profileRepo.Setup(r => r.ReplaceForBrand(It.IsAny<long>(), It.IsAny<IEnumerable<BrandProfile>>()))
            .Returns((long _, IEnumerable<BrandProfile> p) => p.ToList());
        _image.Setup(i => i.GetImageUrl(It.IsAny<string>())).Returns((string key) => $"https://cdn.example/viralt/{key}");
    }

    private BrandService Sut(PlanDefinition plan = null) => new(
        _repo.Object, _profileRepo.Object, _userRepo.Object, _image.Object, _cleanup.Object, new BrandValidator(),
        TestPlans.Limits(plan ?? PlanCatalog.Enterprise, new Mock<ICampaignRepository<Campaign>>().Object, _repo.Object));

    private static BrandSaveInfo Save(string name = "Marca Legal", long brandId = 0, params BrandProfileInfo[] profiles) => new()
    {
        BrandId = brandId,
        Name = name,
        WebsiteUrl = "https://www.marca.com.br",
        Profiles = profiles.ToList()
    };

    private static BrandProfileInfo P(BrandNetwork network, string url, string label = null) =>
        new() { Network = (int)network, Url = url, Label = label };

    private Brand Existing(long brandId = 10, long userId = UserA, string name = "Marca Legal", string logo = null,
        params (BrandNetwork Network, string Url)[] profiles)
    {
        var brand = new Brand
        {
            BrandId = brandId,
            UserId = userId,
            Name = name,
            Slug = "marca-legal",
            LogoImage = logo,
            WebsiteUrl = "https://www.marca.com.br",
            CreatedAt = new DateTime(2026, 12, 1)
        };
        foreach (var (network, url) in profiles)
            brand.Profiles.Add(new BrandProfile { BrandId = brandId, Network = (int)network, Url = url, Label = network == BrandNetwork.Link ? "App" : null });
        _repo.Setup(r => r.GetByIdAndUser(brandId, userId)).Returns(brand);
        _repo.Setup(r => r.GetById(brandId)).Returns(brand);
        return brand;
    }

    // ---------------------------------------------------------------- ownership

    [Fact]
    public void Get_ShouldThrowBrandNotFound_WhenBrandIsOfAnotherOwner()
    {
        Existing(userId: UserB);

        var ex = Assert.Throws<NotFoundException>(() => Sut().Get(10, UserA));

        Assert.Equal(BrandCodes.BRAND_NOT_FOUND, ex.Code);
        Assert.Equal(BrandService.MSG_BRAND_NOT_FOUND, ex.Message);
    }

    [Fact]
    public void Get_ShouldReturnBrandWithLogoUrlAndCampaignCount_WhenOwner()
    {
        Existing(logo: OwnLogo, profiles: new[] { (BrandNetwork.X, "https://x.com/marca"), (BrandNetwork.Instagram, "https://www.instagram.com/marca/") });
        _repo.Setup(r => r.CountCampaigns(10)).Returns(3);

        var brand = Sut().Get(10, UserA);

        Assert.Equal(10, brand.BrandId);
        Assert.Equal(OwnLogo, brand.LogoImage);
        Assert.Equal($"https://cdn.example/viralt/{OwnLogo}", brand.LogoImageUrl);
        Assert.Equal(3, brand.CampaignCount);
        // Profiles ordered by network.
        Assert.Equal(new[] { (int)BrandNetwork.Instagram, (int)BrandNetwork.X }, brand.Profiles.Select(p => p.Network));
    }

    [Fact]
    public void Update_ShouldThrowBrandNotFound_AndSaveNothing_WhenBrandIsOfAnotherOwner()
    {
        Existing(userId: UserB);

        var ex = Assert.Throws<NotFoundException>(() => Sut().Update(Save(brandId: 10), UserA));

        Assert.Equal(BrandCodes.BRAND_NOT_FOUND, ex.Code);
        _repo.Verify(r => r.Update(It.IsAny<Brand>()), Times.Never);
        _profileRepo.Verify(r => r.ReplaceForBrand(It.IsAny<long>(), It.IsAny<IEnumerable<BrandProfile>>()), Times.Never);
    }

    [Fact]
    public void Delete_ShouldThrowBrandNotFound_AndDeleteNothing_WhenBrandIsOfAnotherOwner()
    {
        Existing(userId: UserB);

        var ex = Assert.Throws<NotFoundException>(() => Sut().Delete(10, UserA));

        Assert.Equal(BrandCodes.BRAND_NOT_FOUND, ex.Code);
        _repo.Verify(r => r.Delete(It.IsAny<long>()), Times.Never);
    }

    [Fact]
    public void List_ShouldReturnOnlyOwnerBrandsWithCountsAndLimit()
    {
        _repo.Setup(r => r.ListByUser(UserA)).Returns(new[]
        {
            new Brand { BrandId = 1, UserId = UserA, Name = "A", Slug = "a" },
            new Brand { BrandId = 2, UserId = UserA, Name = "B", Slug = "b" }
        });
        _repo.Setup(r => r.CountCampaignsByUser(UserA)).Returns(new Dictionary<long, int> { [2] = 4 });

        var result = Sut(PlanCatalog.Business).List(UserA);

        Assert.True(result.Sucesso);
        Assert.Equal(2, result.Count);
        Assert.Equal(PlanCatalog.Business.MaxBrands, result.Max);
        Assert.Equal(new[] { 0, 4 }, result.Brands.Select(b => b.CampaignCount));
        _repo.Verify(r => r.ListByUser(UserA), Times.Once);
    }

    // ---------------------------------------------------------------- insert: e-mail and limit

    [Fact]
    public void Insert_ShouldThrowEmailNotConfirmed_WhenAccountEmailIsNotConfirmed()
    {
        _userRepo.Setup(r => r.GetByIdAsync(UserA)).ReturnsAsync(new User { UserId = UserA, EmailConfirmedAt = null });

        var ex = Assert.Throws<ForbiddenException>(() => Sut().Insert(Save(), UserA));

        Assert.Equal(CampaignCodes.EMAIL_NOT_CONFIRMED, ex.Code);
        Assert.Equal(BrandService.MSG_EMAIL_NOT_CONFIRMED, ex.Message);
        _repo.Verify(r => r.Insert(It.IsAny<Brand>()), Times.Never);
    }

    [Fact]
    public void Insert_ShouldThrowEmailNotConfirmed_WhenUserIsMissing()
    {
        _userRepo.Setup(r => r.GetByIdAsync(UserA)).ReturnsAsync((User)null);

        var ex = Assert.Throws<ForbiddenException>(() => Sut().Insert(Save(), UserA));

        Assert.Equal(CampaignCodes.EMAIL_NOT_CONFIRMED, ex.Code);
    }

    [Theory]
    [InlineData(PlanCatalog.FREE, 1, true, PlanCatalog.BASIC)]
    [InlineData(PlanCatalog.FREE, 0, false, null)]
    [InlineData(PlanCatalog.BASIC, 3, true, PlanCatalog.BUSINESS)]
    [InlineData(PlanCatalog.BASIC, 2, false, null)]
    [InlineData(PlanCatalog.BUSINESS, 10, true, PlanCatalog.ENTERPRISE)]
    [InlineData(PlanCatalog.BUSINESS, 9, false, null)]
    [InlineData(PlanCatalog.ENTERPRISE, 500, false, null)]
    public void Insert_ShouldApplyBrandLimitOfThePlan(string planKey, int existing, bool refused, string requiredPlan)
    {
        var plan = PlanCatalog.Get(planKey);
        _repo.Setup(r => r.CountByUser(UserA)).Returns(existing);

        if (refused)
        {
            var ex = Assert.Throws<PlanLimitException>(() => Sut(plan).Insert(Save(), UserA));
            Assert.Equal(BillingCodes.PLAN_LIMIT_REACHED, ex.Code);
            Assert.Equal(PlanLimitKinds.BRANDS, ex.Limit);
            Assert.Equal(existing, ex.Current);
            Assert.Equal(plan.MaxBrands, ex.Max);
            Assert.Equal(requiredPlan, ex.RequiredPlan);
            Assert.Contains(plan.MaxBrands.ToString(), ex.Message);
            _repo.Verify(r => r.Insert(It.IsAny<Brand>()), Times.Never);
        }
        else
        {
            Assert.Equal(100, Sut(plan).Insert(Save(), UserA).BrandId);
        }
    }

    [Fact]
    public void Insert_ShouldCheckEmailBeforeThePlanLimit()
    {
        _userRepo.Setup(r => r.GetByIdAsync(UserA)).ReturnsAsync(new User { UserId = UserA, EmailConfirmedAt = null });
        _repo.Setup(r => r.CountByUser(UserA)).Returns(5);

        var ex = Assert.Throws<ForbiddenException>(() => Sut(PlanCatalog.Free).Insert(Save(), UserA));

        Assert.IsNotType<PlanLimitException>(ex);
        Assert.Equal(CampaignCodes.EMAIL_NOT_CONFIRMED, ex.Code);
    }

    [Fact]
    public void Update_ShouldBeAllowed_WhenAccountIsAboveThePlanLimit()
    {
        var brand = new Brand { BrandId = 10, UserId = UserA, Name = "Marca", Slug = "marca" };
        _repo.Setup(r => r.GetByIdAndUser(10, UserA)).Returns(brand);
        _repo.Setup(r => r.GetById(10)).Returns(brand);
        _repo.Setup(r => r.CountByUser(UserA)).Returns(4);

        var result = Sut(PlanCatalog.Free).Update(Save(brandId: 10), UserA);

        Assert.Equal(10, result.BrandId);
        _repo.Verify(r => r.Update(It.IsAny<Brand>()), Times.Once);
    }

    [Theory]
    [InlineData(PlanCatalog.FREE, 1)]
    [InlineData(PlanCatalog.BASIC, 3)]
    [InlineData(PlanCatalog.BUSINESS, 10)]
    [InlineData(PlanCatalog.ENTERPRISE, null)]
    public void List_ShouldReportMaxOfThePlan(string planKey, int? max)
    {
        _repo.Setup(r => r.ListByUser(UserA)).Returns(Array.Empty<Brand>());

        Assert.Equal(max, Sut(PlanCatalog.Get(planKey)).List(UserA).Max);
    }

    // ---------------------------------------------------------------- insert: happy path, owner, profiles

    [Fact]
    public void Insert_ShouldUseAuthenticatedOwner_TrimFields_AndNormalizeInstagramProfile()
    {
        Brand saved = null;
        _repo.Setup(r => r.Insert(It.IsAny<Brand>())).Returns((Brand b) => { saved = b; b.BrandId = 100; return b; });
        var dto = new BrandSaveInfo
        {
            Name = "  Café Bom  ",
            LogoImage = OwnLogo,
            WebsiteUrl = "  https://cafebom.com.br  ",
            ContactEmail = "  contato@cafebom.com.br ",
            ShowContactEmail = true,
            Profiles = new List<BrandProfileInfo>
            {
                P(BrandNetwork.Instagram, "@CafeBom"),
                P(BrandNetwork.X, " https://x.com/cafebom "),
                P(BrandNetwork.Link, "https://apps.apple.com/app/cafebom", "  App Store  ")
            }
        };

        var result = Sut().Insert(dto, UserA);

        Assert.NotNull(saved);
        Assert.Equal(UserA, saved.UserId);
        Assert.Equal("Café Bom", saved.Name);
        Assert.Equal("cafe-bom", saved.Slug);
        Assert.Equal("https://cafebom.com.br", saved.WebsiteUrl);
        Assert.Equal("contato@cafebom.com.br", saved.ContactEmail);
        Assert.True(saved.ShowContactEmail);
        Assert.Equal(OwnLogo, saved.LogoImage);
        Assert.Equal("https://www.instagram.com/cafebom/", saved.Profiles.Single(p => p.Network == (int)BrandNetwork.Instagram).Url);
        Assert.Equal("https://x.com/cafebom", saved.Profiles.Single(p => p.Network == (int)BrandNetwork.X).Url);
        var link = saved.Profiles.Single(p => p.Network == (int)BrandNetwork.Link);
        Assert.Equal("App Store", link.Label);
        Assert.Null(saved.Profiles.Single(p => p.Network == (int)BrandNetwork.X).Label);

        Assert.Equal(100, result.BrandId);
        Assert.Equal(0, result.CampaignCount);
        Assert.Equal($"https://cdn.example/viralt/{OwnLogo}", result.LogoImageUrl);
    }

    [Fact]
    public void Insert_ShouldIgnoreLabel_ForSocialNetworks()
    {
        Brand saved = null;
        _repo.Setup(r => r.Insert(It.IsAny<Brand>())).Returns((Brand b) => { saved = b; return b; });

        Sut().Insert(Save(profiles: P(BrandNetwork.TikTok, "https://www.tiktok.com/@marca", "rótulo")), UserA);

        Assert.Null(Assert.Single(saved.Profiles).Label);
    }

    [Fact]
    public void Insert_ShouldStoreNullForBlankOptionalFields()
    {
        Brand saved = null;
        _repo.Setup(r => r.Insert(It.IsAny<Brand>())).Returns((Brand b) => { saved = b; return b; });

        var result = Sut().Insert(new BrandSaveInfo { Name = "Marca", LogoImage = " ", WebsiteUrl = "", ContactEmail = "  " }, UserA);

        Assert.Null(saved.LogoImage);
        Assert.Null(saved.WebsiteUrl);
        Assert.Null(saved.ContactEmail);
        Assert.Null(result.LogoImageUrl);
    }

    // ---------------------------------------------------------------- slug

    [Fact]
    public void Insert_ShouldGenerateUniqueSlug_WhenSlugIsTaken()
    {
        Brand saved = null;
        _repo.Setup(r => r.Insert(It.IsAny<Brand>())).Returns((Brand b) => { saved = b; return b; });
        _repo.Setup(r => r.SlugExists(UserA, "cafe-bom", null)).Returns(true);
        _repo.Setup(r => r.SlugExists(UserA, "cafe-bom-2", null)).Returns(true);

        Sut().Insert(Save("Café Bom"), UserA);

        Assert.Equal("cafe-bom-3", saved.Slug);
    }

    [Fact]
    public void Insert_ShouldUseFallbackSlug_WhenNameHasNoLettersOrDigits()
    {
        Brand saved = null;
        _repo.Setup(r => r.Insert(It.IsAny<Brand>())).Returns((Brand b) => { saved = b; return b; });
        _repo.Setup(r => r.SlugExists(UserA, BrandService.FALLBACK_SLUG, null)).Returns(true);

        Sut().Insert(Save("🎉🎉"), UserA);

        Assert.Equal($"{BrandService.FALLBACK_SLUG}-2", saved.Slug);
    }

    [Fact]
    public void Update_ShouldKeepSlug_WhenNameDoesNotChange()
    {
        var existing = Existing();

        var result = Sut().Update(Save("  Marca Legal ", 10), UserA);

        Assert.Equal("marca-legal", result.Slug);
        Assert.Equal("marca-legal", existing.Slug);
        _repo.Verify(r => r.SlugExists(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<long?>()), Times.Never);
    }

    [Fact]
    public void Update_ShouldRegenerateSlugExcludingItself_WhenNameChanges()
    {
        Existing();
        _repo.Setup(r => r.SlugExists(UserA, "nova-marca", 10L)).Returns(true);

        var result = Sut().Update(Save("Nova Marca", 10), UserA);

        Assert.Equal("Nova Marca", result.Name);
        Assert.Equal("nova-marca-2", result.Slug);
        _repo.Verify(r => r.SlugExists(UserA, "nova-marca", 10L), Times.Once);
    }

    // ---------------------------------------------------------------- logo

    [Fact]
    public void Insert_ShouldRefuseLogoOfAnotherAccount()
    {
        var dto = Save();
        dto.LogoImage = ForeignLogo;

        var ex = Assert.Throws<DomainValidationException>(() => Sut().Insert(dto, UserA));

        Assert.Equal(CampaignImageRules.INVALID_IMAGE, ex.Message);
        _repo.Verify(r => r.Insert(It.IsAny<Brand>()), Times.Never);
    }

    [Theory]
    [InlineData("https://cdn.qualquer.com/logo.png")]
    [InlineData("campaigns/7/nao-e-guid.png")]
    public void Insert_ShouldRefuseLogoThatIsNotAPlatformKeyOfTheOwner(string logo)
    {
        var dto = Save();
        dto.LogoImage = logo;

        Assert.Throws<DomainValidationException>(() => Sut().Insert(dto, UserA));
    }

    [Fact]
    public void Update_ShouldRefuseLogoOfAnotherAccount()
    {
        Existing(logo: OwnLogo);
        var dto = Save(brandId: 10);
        dto.LogoImage = ForeignLogo;

        var ex = Assert.Throws<DomainValidationException>(() => Sut().Update(dto, UserA));

        Assert.Equal(CampaignImageRules.INVALID_IMAGE, ex.Message);
        _repo.Verify(r => r.Update(It.IsAny<Brand>()), Times.Never);
    }

    [Fact]
    public void Update_ShouldAcceptUnchangedLegacyLogo()
    {
        const string legacy = "https://legado.example.com/logo.png";
        Existing(logo: legacy);
        var dto = Save(brandId: 10);
        dto.LogoImage = legacy;

        var result = Sut().Update(dto, UserA);

        Assert.Equal(legacy, result.LogoImage);
        _cleanup.Verify(c => c.DeleteUnreferenced(It.IsAny<IEnumerable<string>>()), Times.Never);
    }

    [Fact]
    public void Update_ShouldCleanUpPreviousLogo_WhenLogoIsReplaced()
    {
        Existing(logo: OwnLogo);
        var dto = Save(brandId: 10);
        dto.LogoImage = OtherOwnLogo;

        var result = Sut().Update(dto, UserA);

        Assert.Equal(OtherOwnLogo, result.LogoImage);
        _cleanup.Verify(c => c.DeleteUnreferenced(It.Is<IEnumerable<string>>(v => v.SequenceEqual(new[] { OwnLogo }))), Times.Once);
    }

    [Fact]
    public void Update_ShouldCleanUpPreviousLogo_WhenLogoIsRemoved()
    {
        Existing(logo: OwnLogo);

        var result = Sut().Update(Save(brandId: 10), UserA);

        Assert.Null(result.LogoImage);
        _cleanup.Verify(c => c.DeleteUnreferenced(It.Is<IEnumerable<string>>(v => v.SequenceEqual(new[] { OwnLogo }))), Times.Once);
    }

    // ---------------------------------------------------------------- validation (BrandValidator)

    public static TheoryData<BrandSaveInfo, string, string> InvalidInputs => new()
    {
        { new BrandSaveInfo { Name = "   " }, BrandValidator.MSG_NAME_REQUIRED, null },
        { new BrandSaveInfo { Name = null }, BrandValidator.MSG_NAME_REQUIRED, null },
        { new BrandSaveInfo { Name = new string('a', 121) }, BrandValidator.MSG_NAME_TOO_LONG, null },
        { new BrandSaveInfo { Name = "Marca", WebsiteUrl = "marca.com.br" }, BrandValidator.MSG_WEBSITE_INVALID, null },
        { new BrandSaveInfo { Name = "Marca", WebsiteUrl = "ftp://marca.com.br" }, BrandValidator.MSG_WEBSITE_INVALID, null },
        { new BrandSaveInfo { Name = "Marca", WebsiteUrl = "https://marca.com.br/" + new string('a', 500) }, BrandValidator.MSG_WEBSITE_INVALID, null },
        { new BrandSaveInfo { Name = "Marca", ContactEmail = "nao-e-email" }, BrandValidator.MSG_EMAIL_INVALID, null },
        { new BrandSaveInfo { Name = "Marca", ContactEmail = new string('a', 250) + "@marca.com.br" }, BrandValidator.MSG_EMAIL_INVALID, null },
        {
            new BrandSaveInfo { Name = "Marca", Profiles = new List<BrandProfileInfo> { new() { Network = 50, Url = "https://x.com/a" } } },
            BrandValidator.MSG_NETWORK_UNKNOWN, BrandCodes.INVALID_BRAND_PROFILE
        },
        {
            new BrandSaveInfo { Name = "Marca", Profiles = new List<BrandProfileInfo> { new() { Network = (int)BrandNetwork.Instagram, Url = "https://www.facebook.com/marca" } } },
            string.Format(BrandValidator.MSG_PROFILE_URL_INVALID, "Instagram"), BrandCodes.INVALID_BRAND_PROFILE
        },
        {
            new BrandSaveInfo { Name = "Marca", Profiles = new List<BrandProfileInfo> { new() { Network = (int)BrandNetwork.TikTok, Url = "" } } },
            string.Format(BrandValidator.MSG_PROFILE_URL_INVALID, "TikTok"), BrandCodes.INVALID_BRAND_PROFILE
        },
        {
            new BrandSaveInfo { Name = "Marca", Profiles = new List<BrandProfileInfo> { new() { Network = (int)BrandNetwork.X, Url = "https://x.com/" + new string('a', 500) } } },
            string.Format(BrandValidator.MSG_PROFILE_URL_INVALID, "X"), BrandCodes.INVALID_BRAND_PROFILE
        },
        {
            new BrandSaveInfo
            {
                Name = "Marca",
                Profiles = new List<BrandProfileInfo>
                {
                    new() { Network = (int)BrandNetwork.X, Url = "https://x.com/marca" },
                    new() { Network = (int)BrandNetwork.X, Url = "https://x.com/outra" }
                }
            },
            string.Format(BrandValidator.MSG_PROFILE_DUPLICATE, "X"), BrandCodes.INVALID_BRAND_PROFILE
        },
        {
            new BrandSaveInfo { Name = "Marca", Profiles = new List<BrandProfileInfo> { new() { Network = (int)BrandNetwork.Link, Url = "https://apps.apple.com/app/x" } } },
            BrandValidator.MSG_LINK_LABEL, BrandCodes.INVALID_BRAND_PROFILE
        },
        {
            new BrandSaveInfo { Name = "Marca", Profiles = new List<BrandProfileInfo> { new() { Network = (int)BrandNetwork.Link, Url = "https://apps.apple.com/app/x", Label = new string('r', 81) } } },
            BrandValidator.MSG_LINK_LABEL, BrandCodes.INVALID_BRAND_PROFILE
        },
        {
            new BrandSaveInfo
            {
                Name = "Marca",
                Profiles = Enumerable.Range(1, 11)
                    .Select(i => new BrandProfileInfo { Network = (int)BrandNetwork.Link, Url = $"https://loja{i}.example.com", Label = $"Loja {i}" })
                    .ToList()
            },
            BrandValidator.MSG_TOO_MANY_LINKS, BrandCodes.INVALID_BRAND_PROFILE
        }
    };

    [Theory]
    [MemberData(nameof(InvalidInputs))]
    public void Insert_ShouldThrowValidation_WithMessageAndCode(BrandSaveInfo dto, string expectedError, string expectedCode)
    {
        var ex = Assert.Throws<DomainValidationException>(() => Sut().Insert(dto, UserA));

        Assert.Equal(BrandService.MSG_INVALID_BRAND, ex.Message);
        Assert.Contains(expectedError, ex.Errors);
        Assert.Equal(expectedCode, ex.Code);
        _repo.Verify(r => r.Insert(It.IsAny<Brand>()), Times.Never);
    }

    [Theory]
    [MemberData(nameof(InvalidInputs))]
    public void Update_ShouldThrowValidation_BeforeReadingTheBrand(BrandSaveInfo dto, string expectedError, string expectedCode)
    {
        dto.BrandId = 10;

        var ex = Assert.Throws<DomainValidationException>(() => Sut().Update(dto, UserA));

        Assert.Contains(expectedError, ex.Errors);
        Assert.Equal(expectedCode, ex.Code);
        _repo.Verify(r => r.Update(It.IsAny<Brand>()), Times.Never);
    }

    [Fact]
    public void Insert_ShouldThrowValidation_WhenBodyIsNull()
    {
        var ex = Assert.Throws<DomainValidationException>(() => Sut().Insert(null, UserA));

        Assert.Contains(BrandValidator.MSG_NAME_REQUIRED, ex.Errors);
    }

    [Fact]
    public void Insert_ShouldAccept_TenExtraLinksAndOneProfilePerNetwork()
    {
        var dto = Save(profiles: Enumerable.Range(1, 10)
            .Select(i => P(BrandNetwork.Link, $"https://loja{i}.example.com", $"Loja {i}"))
            .Append(P(BrandNetwork.Instagram, "@marca"))
            .Append(P(BrandNetwork.X, "https://twitter.com/marca"))
            .Append(P(BrandNetwork.Substack, "https://marca.substack.com"))
            .ToArray());
        dto.Name = new string('n', 120);
        dto.ContactEmail = "contato@marca.com.br";

        var result = Sut().Insert(dto, UserA);

        Assert.Equal(13, result.Profiles.Count);
    }

    // ---------------------------------------------------------------- update: profiles replaced and in use

    [Fact]
    public void Update_ShouldReplaceProfiles_AndSaveEveryField()
    {
        var existing = Existing(profiles: new[] { (BrandNetwork.X, "https://x.com/marca"), (BrandNetwork.TikTok, "https://www.tiktok.com/@marca") });
        IEnumerable<BrandProfile> replaced = null;
        _profileRepo.Setup(r => r.ReplaceForBrand(10, It.IsAny<IEnumerable<BrandProfile>>()))
            .Returns((long _, IEnumerable<BrandProfile> p) => { replaced = p.ToList(); return replaced.ToList(); });
        var dto = Save(brandId: 10, profiles: new[]
        {
            P(BrandNetwork.Instagram, "https://instagram.com/Marca"),
            P(BrandNetwork.Link, "https://play.google.com/store/apps/details?id=br.marca", "Google Play")
        });
        dto.ContactEmail = "oi@marca.com.br";
        dto.ShowContactEmail = true;

        var result = Sut().Update(dto, UserA);

        Assert.Collection(replaced.OrderBy(p => p.Network),
            p => { Assert.Equal((int)BrandNetwork.Instagram, p.Network); Assert.Equal("https://www.instagram.com/marca/", p.Url); },
            p => { Assert.Equal((int)BrandNetwork.Link, p.Network); Assert.Equal("Google Play", p.Label); });
        Assert.Equal(new[] { (int)BrandNetwork.Instagram, (int)BrandNetwork.Link }, result.Profiles.Select(p => p.Network));
        Assert.Equal("oi@marca.com.br", result.ContactEmail);
        Assert.True(result.ShowContactEmail);
        Assert.NotNull(existing.UpdatedAt);
        _repo.Verify(r => r.Update(It.Is<Brand>(b => b.BrandId == 10 && b.UserId == UserA)), Times.Once);
    }

    [Fact]
    public void Update_ShouldThrowProfileInUse_WhenRemovingProfileUsedByEntryWithBrandProfile()
    {
        Existing(profiles: new[] { (BrandNetwork.X, "https://x.com/marca"), (BrandNetwork.TikTok, "https://www.tiktok.com/@marca") });
        _entries.Add((5, "Verão", (int)EntryActionType.X, true, null));
        _entries.Add((5, "Verão", (int)EntryActionType.X, true, null));
        _entries.Add((3, "Natal", (int)EntryActionType.X, true, null));
        _entries.Add((9, "Outra", (int)EntryActionType.TikTok, true, null)); // TikTok stays: not blocked

        var ex = Assert.Throws<BrandProfileInUseException>(() =>
            Sut().Update(Save(brandId: 10, profiles: P(BrandNetwork.TikTok, "https://www.tiktok.com/@marca")), UserA));

        Assert.Equal(BrandCodes.BRAND_PROFILE_IN_USE, ex.Code);
        Assert.Equal(BrandService.MSG_PROFILE_IN_USE, ex.Message);
        Assert.Equal(new long[] { 3, 5 }, ex.Campaigns.Select(c => c.CampaignId));
        Assert.Equal(new[] { "Natal", "Verão" }, ex.Campaigns.Select(c => c.Title));
        Assert.IsAssignableFrom<ConflictException>(ex);
        _repo.Verify(r => r.Update(It.IsAny<Brand>()), Times.Never);
        _profileRepo.Verify(r => r.ReplaceForBrand(It.IsAny<long>(), It.IsAny<IEnumerable<BrandProfile>>()), Times.Never);
    }

    [Fact]
    public void Update_ShouldThrowProfileInUse_WhenChangingProfileUsedByContentLink()
    {
        Existing(profiles: new[] { (BrandNetwork.TikTok, "https://www.tiktok.com/@marca") });
        _entries.Add((5, "Verão", (int)EntryActionType.TikTok, false, "https://www.tiktok.com/@marca/video/1"));

        var ex = Assert.Throws<BrandProfileInUseException>(() =>
            Sut().Update(Save(brandId: 10, profiles: P(BrandNetwork.TikTok, "https://www.tiktok.com/@novamarca")), UserA));

        Assert.Equal(5, Assert.Single(ex.Campaigns).CampaignId);
    }

    [Fact]
    public void Update_ShouldThrowProfileInUse_WhenRemovingWebsiteUsedByVisitPage()
    {
        Existing();
        _entries.Add((5, "Verão", (int)EntryActionType.VisitPage, true, null));
        var dto = Save(brandId: 10);
        dto.WebsiteUrl = null;

        var ex = Assert.Throws<BrandProfileInUseException>(() => Sut().Update(dto, UserA));

        Assert.Equal(5, Assert.Single(ex.Campaigns).CampaignId);
    }

    [Fact]
    public void Update_ShouldThrowProfileInUse_WhenRemovingExtraLinkUsedByDownloadApp()
    {
        Existing(profiles: new[] { (BrandNetwork.Link, "https://apps.apple.com/app/marca") });
        _entries.Add((6, "App", (int)EntryActionType.DownloadApp, false, "https://apps.apple.com/app/marca/id1"));

        var ex = Assert.Throws<BrandProfileInUseException>(() => Sut().Update(Save(brandId: 10), UserA));

        Assert.Equal(6, Assert.Single(ex.Campaigns).CampaignId);
    }

    [Fact]
    public void Update_ShouldAllowChange_WhenEntriesStillResolveOrAreLegacy()
    {
        Existing(profiles: new[] { (BrandNetwork.X, "https://x.com/marca"), (BrandNetwork.Instagram, "https://www.instagram.com/marca/") });
        // Same profile kept with another spelling (still resolves).
        _entries.Add((1, "A", (int)EntryActionType.X, false, "https://x.com/marca/status/1"));
        // Legacy content link that did not belong to the brand before: not protected.
        _entries.Add((2, "B", (int)EntryActionType.TikTok, false, "https://www.tiktok.com/@qualquer/video/1"));
        // Instagram post: host of the network, the brand keeps an Instagram profile (changed).
        _entries.Add((3, "C", (int)EntryActionType.InstagramLike, false, "https://www.instagram.com/p/ABC/"));
        // Website kept.
        _entries.Add((4, "D", (int)EntryActionType.VisitPage, true, null));

        var result = Sut().Update(Save(brandId: 10, profiles: new[]
        {
            P(BrandNetwork.X, "https://www.x.com/Marca/"),
            P(BrandNetwork.Instagram, "@outro_perfil")
        }), UserA);

        Assert.Equal(2, result.Profiles.Count);
        _repo.Verify(r => r.Update(It.IsAny<Brand>()), Times.Once);
    }

    // ---------------------------------------------------------------- delete

    [Fact]
    public void Delete_ShouldThrowHasCampaigns_WhenBrandHasAnyCampaign()
    {
        Existing(logo: OwnLogo);
        _repo.Setup(r => r.CountCampaigns(10)).Returns(1);

        var ex = Assert.Throws<ConflictException>(() => Sut().Delete(10, UserA));

        Assert.Equal(BrandCodes.BRAND_HAS_CAMPAIGNS, ex.Code);
        Assert.Equal(BrandService.MSG_HAS_CAMPAIGNS, ex.Message);
        _repo.Verify(r => r.Delete(It.IsAny<long>()), Times.Never);
        _cleanup.Verify(c => c.DeleteUnreferenced(It.IsAny<IEnumerable<string>>()), Times.Never);
    }

    [Fact]
    public void Delete_ShouldDeleteBrandAndCleanUpLogo_WhenBrandHasNoCampaigns()
    {
        Existing(logo: OwnLogo);
        _repo.Setup(r => r.CountCampaigns(10)).Returns(0);

        Sut().Delete(10, UserA);

        _repo.Verify(r => r.Delete(10), Times.Once);
        _cleanup.Verify(c => c.DeleteUnreferenced(It.Is<IEnumerable<string>>(v => v.SequenceEqual(new[] { OwnLogo }))), Times.Once);
    }

    // ---------------------------------------------------------------- networks

    [Fact]
    public void Networks_ShouldReturnTheCatalog()
    {
        var networks = Sut().Networks();

        Assert.Equal(28, networks.Count);
        Assert.Equal((int)BrandNetwork.Link, networks.Last().Network);
        Assert.Equal(new[] { 9 }, networks.Single(n => n.Network == (int)BrandNetwork.Facebook).EntryTypes);
    }
}
