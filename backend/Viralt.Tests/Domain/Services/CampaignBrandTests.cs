using Moq;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.Domain.Validators;
using Viralt.DTO.Brand;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T026 (feature 014, US2, research R5/R7) — campaign ↔ brand in <see cref="CampaignService"/>: a new
/// campaign requires a brand of its owner (400 <c>BRAND_REQUIRED</c>, 404 <c>BRAND_NOT_FOUND</c>), the
/// brand can change only while the campaign is not published and has no participants (409
/// <c>BRAND_CHANGE_NOT_ALLOWED</c>) and the entries are revalidated against the new brand
/// (<c>BRAND_PROFILE_MISSING</c> / <c>URL_NOT_FROM_BRAND</c>), the duplicate keeps the brand,
/// <c>canChangeBrand</c> on the reads and (feature 015, research R7) <c>logoImageUrl</c> = brand logo only,
/// with the legacy campaign logo discarded on read and never written.
/// </summary>
public class CampaignBrandTests
{
    private const long Owner = 1;
    private const long OtherOwner = 2;
    private const long CampaignId = 100;
    private const long BrandA = 9;
    private const long BrandB = 10;
    private const long ForeignBrand = 77;
    private const string Cdn = "https://cdn.viralt.test/";

    private const string BrandALogo = "campaigns/1/brand-a.png";
    private const string BrandBLogo = "campaigns/1/brand-b.png";
    private const string LegacyLogo = "campaigns/1/legacy.png";

    private readonly Mock<ICampaignRepository<Campaign>> _campaignRepo = new();
    private readonly Mock<IBrandRepository<Brand>> _brandRepo = new();
    private readonly Mock<ICampaignEntryRepository<CampaignEntry>> _entryRepo = new();
    private readonly Mock<IImageAppService> _images = new();
    private readonly Brand _brandA;
    private readonly Brand _brandB;
    private readonly CampaignService _sut;

    public CampaignBrandTests()
    {
        _campaignRepo.Setup(r => r.Insert(It.IsAny<Campaign>())).Returns<Campaign>(c => c);
        _campaignRepo.Setup(r => r.Update(It.IsAny<Campaign>())).Returns<Campaign>(c => c);
        _entryRepo.Setup(r => r.ListEntries(It.IsAny<long>())).Returns(new List<CampaignEntry>());
        _images.Setup(i => i.GetImageUrl(It.IsAny<string>()))
            .Returns<string>(key => string.IsNullOrEmpty(key) ? null : Cdn + key);

        _brandA = new Brand
        {
            BrandId = BrandA, UserId = Owner, Name = "Marca A", LogoImage = BrandALogo,
            WebsiteUrl = "https://marca-a.com",
            Profiles = new List<BrandProfile>
            {
                new() { BrandId = BrandA, Network = (int)BrandNetwork.Instagram, Url = "https://www.instagram.com/marcaa/" },
                new() { BrandId = BrandA, Network = (int)BrandNetwork.TikTok, Url = "https://www.tiktok.com/@marcaa" }
            }
        };
        _brandB = new Brand
        {
            BrandId = BrandB, UserId = Owner, Name = "Marca B", LogoImage = BrandBLogo,
            WebsiteUrl = "https://marca-b.com",
            Profiles = new List<BrandProfile>
            {
                new() { BrandId = BrandB, Network = (int)BrandNetwork.Instagram, Url = "https://www.instagram.com/marcab/" }
            }
        };
        _brandRepo.Setup(r => r.GetById(BrandA)).Returns(_brandA);
        _brandRepo.Setup(r => r.GetById(BrandB)).Returns(_brandB);
        _brandRepo.Setup(r => r.GetById(ForeignBrand)).Returns(new Brand { BrandId = ForeignBrand, UserId = OtherOwner, Name = "Alheia" });
        _brandRepo.Setup(r => r.ListByUser(Owner)).Returns(new List<Brand> { _brandA, _brandB });

        _sut = new CampaignService(_campaignRepo.Object, _brandRepo.Object, _entryRepo.Object, ConfirmedUserRepository.Create(),
            _images.Object, new Mock<ICampaignImageCleanupService>().Object, new CampaignValidator(), TestPlans.Unlimited());
    }

    // ---------- helpers ----------

    private Campaign GivenStoredCampaign(long? brandId = BrandA, bool isPublished = false, bool hasParticipants = false,
        string logoImage = null)
    {
        var campaign = new Campaign
        {
            CampaignId = CampaignId, UserId = Owner, Title = "Campanha", Slug = "campanha",
            IsPublished = isPublished, BrandId = brandId, LogoImage = logoImage
        };
        _campaignRepo.Setup(r => r.GetById(CampaignId)).Returns(campaign);
        _campaignRepo.Setup(r => r.HasParticipants(CampaignId)).Returns(hasParticipants);
        return campaign;
    }

    private void GivenEntries(params CampaignEntry[] entries) =>
        _entryRepo.Setup(r => r.ListEntries(CampaignId)).Returns(entries.ToList());

    private static CampaignInfo NewDto(long? brandId) =>
        new() { Title = "Nova campanha", Slug = "nova-campanha", BrandId = brandId };

    private static CampaignInfo UpdateDto(long? brandId, bool isPublished = false) =>
        new() { CampaignId = CampaignId, Title = "Campanha", Slug = "campanha", BrandId = brandId, IsPublished = isPublished };

    // ---------- insert ----------

    [Theory]
    [InlineData(null)]
    [InlineData(0L)]
    [InlineData(-1L)]
    public void Insert_ShouldThrowBrandRequired_WhenBrandIsMissing(long? brandId)
    {
        var ex = Assert.Throws<DomainValidationException>(() => _sut.Insert(NewDto(brandId), Owner));

        Assert.Equal(BrandCodes.BRAND_REQUIRED, ex.Code);
        Assert.Equal(CampaignService.BRAND_REQUIRED, ex.Message);
        _campaignRepo.Verify(r => r.Insert(It.IsAny<Campaign>()), Times.Never);
    }

    [Fact]
    public void Insert_ShouldThrowNotFound_WhenBrandBelongsToAnotherOwner()
    {
        var ex = Assert.Throws<NotFoundException>(() => _sut.Insert(NewDto(ForeignBrand), Owner));

        Assert.Equal(BrandCodes.BRAND_NOT_FOUND, ex.Code);
        _campaignRepo.Verify(r => r.Insert(It.IsAny<Campaign>()), Times.Never);
    }

    [Fact]
    public void Insert_ShouldThrowNotFound_WhenBrandDoesNotExist()
    {
        var ex = Assert.Throws<NotFoundException>(() => _sut.Insert(NewDto(12345), Owner));

        Assert.Equal(BrandCodes.BRAND_NOT_FOUND, ex.Code);
    }

    [Fact]
    public void Insert_ShouldLinkTheBrand_AndIgnoreTheLogoSentForTheCampaign()
    {
        var dto = NewDto(BrandA);
        dto.LogoImage = "campaigns/1/sent-logo.png";

        var created = _sut.Insert(dto, Owner);

        _campaignRepo.Verify(r => r.Insert(It.Is<Campaign>(c => c.BrandId == BrandA && c.LogoImage == null && c.UserId == Owner)), Times.Once);
        Assert.Equal(BrandA, created.BrandId);
        Assert.NotNull(created.Brand);
        Assert.Equal(BrandA, created.Brand.BrandId);
        Assert.Equal("Marca A", created.Brand.Name);
        Assert.Equal(Cdn + BrandALogo, created.Brand.LogoImageUrl);
        Assert.Equal(Cdn + BrandALogo, created.LogoImageUrl);
        Assert.True(created.CanChangeBrand);
    }

    // ---------- update: brand change ----------

    [Fact]
    public void Update_ShouldChangeBrand_WhenUnpublishedAndWithoutParticipants()
    {
        GivenStoredCampaign(BrandA);

        var updated = _sut.Update(UpdateDto(BrandB), Owner);

        _campaignRepo.Verify(r => r.Update(It.Is<Campaign>(c => c.BrandId == BrandB)), Times.Once);
        Assert.Equal(BrandB, updated.BrandId);
        Assert.Equal("Marca B", updated.Brand.Name);
        Assert.Equal(Cdn + BrandBLogo, updated.LogoImageUrl);
        Assert.True(updated.CanChangeBrand);
    }

    [Fact]
    public void Update_ShouldRefuseBrandChange_WhenCampaignIsPublished()
    {
        GivenStoredCampaign(BrandA, isPublished: true);

        var ex = Assert.Throws<ConflictException>(() => _sut.Update(UpdateDto(BrandB, isPublished: true), Owner));

        Assert.Equal(BrandCodes.BRAND_CHANGE_NOT_ALLOWED, ex.Code);
        _campaignRepo.Verify(r => r.Update(It.IsAny<Campaign>()), Times.Never);
    }

    [Fact]
    public void Update_ShouldRefuseBrandChange_WhenCampaignWasPublishedAndIsBeingUnpublished()
    {
        // The stored state decides: a published campaign cannot change brand in the same request that unpublishes it.
        GivenStoredCampaign(BrandA, isPublished: true);

        var ex = Assert.Throws<ConflictException>(() => _sut.Update(UpdateDto(BrandB, isPublished: false), Owner));

        Assert.Equal(BrandCodes.BRAND_CHANGE_NOT_ALLOWED, ex.Code);
    }

    [Fact]
    public void Update_ShouldRefuseBrandChange_WhenCampaignHasParticipants()
    {
        GivenStoredCampaign(BrandA, hasParticipants: true);

        var ex = Assert.Throws<ConflictException>(() => _sut.Update(UpdateDto(BrandB), Owner));

        Assert.Equal(BrandCodes.BRAND_CHANGE_NOT_ALLOWED, ex.Code);
        _campaignRepo.Verify(r => r.Update(It.IsAny<Campaign>()), Times.Never);
    }

    [Fact]
    public void Update_ShouldAllowOtherChanges_WhenPublishedCampaignKeepsItsBrand()
    {
        GivenStoredCampaign(BrandA, isPublished: true, hasParticipants: true);
        var dto = UpdateDto(BrandA, isPublished: true);
        dto.Title = "Novo título";

        var updated = _sut.Update(dto, Owner);

        Assert.Equal("Novo título", updated.Title);
        Assert.Equal(BrandA, updated.BrandId);
        Assert.False(updated.CanChangeBrand);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0L)]
    public void Update_ShouldKeepTheCurrentBrand_WhenBrandIdIsNotSent(long? brandId)
    {
        GivenStoredCampaign(BrandA, isPublished: true);

        var updated = _sut.Update(UpdateDto(brandId, isPublished: true), Owner);

        _campaignRepo.Verify(r => r.Update(It.Is<Campaign>(c => c.BrandId == BrandA)), Times.Once);
        Assert.Equal(BrandA, updated.BrandId);
    }

    [Fact]
    public void Update_ShouldThrowNotFound_WhenNewBrandBelongsToAnotherOwner()
    {
        GivenStoredCampaign(BrandA);

        var ex = Assert.Throws<NotFoundException>(() => _sut.Update(UpdateDto(ForeignBrand), Owner));

        Assert.Equal(BrandCodes.BRAND_NOT_FOUND, ex.Code);
        _campaignRepo.Verify(r => r.Update(It.IsAny<Campaign>()), Times.Never);
    }

    [Fact]
    public void Update_ShouldLetALegacyCampaignWithoutBrandGetOne_EvenWhenPublished()
    {
        GivenStoredCampaign(brandId: null, isPublished: true, hasParticipants: true);

        var updated = _sut.Update(UpdateDto(BrandA, isPublished: true), Owner);

        Assert.Equal(BrandA, updated.BrandId);
    }

    [Fact]
    public void Update_ShouldDiscardTheLegacyLogo_AndIgnoreTheLogoSent()
    {
        GivenStoredCampaign(BrandA, logoImage: LegacyLogo);
        var dto = UpdateDto(BrandA);
        dto.LogoImage = "campaigns/1/other.png";

        var updated = _sut.Update(dto, Owner);

        // Feature 015 (research R7): the legacy logo is never written again; the brand logo is shown.
        _campaignRepo.Verify(r => r.Update(It.Is<Campaign>(c => c.LogoImage == null)), Times.Once);
        Assert.Equal(Cdn + BrandALogo, updated.LogoImageUrl);
        Assert.Null(updated.LogoImage);
    }

    // ---------- update: entries revalidated against the new brand ----------

    [Fact]
    public void Update_ShouldThrowBrandProfileMissing_WhenNewBrandLacksAProfileUsedByAnEntry()
    {
        GivenStoredCampaign(BrandA);
        GivenEntries(new CampaignEntry
        {
            EntryId = 1, CampaignId = CampaignId, EntryType = (int)EntryActionType.TikTok, UseBrandProfile = true
        });

        var ex = Assert.Throws<BrandProfileMissingException>(() => _sut.Update(UpdateDto(BrandB), Owner));

        Assert.Equal(BrandCodes.BRAND_PROFILE_MISSING, ex.Code);
        Assert.Equal((int)BrandNetwork.TikTok, ex.Network);
        _campaignRepo.Verify(r => r.Update(It.IsAny<Campaign>()), Times.Never);
    }

    [Fact]
    public void Update_ShouldChangeBrand_WhenNewBrandHasEveryProfileUsed()
    {
        GivenStoredCampaign(BrandA);
        GivenEntries(
            new CampaignEntry { EntryId = 1, CampaignId = CampaignId, EntryType = (int)EntryActionType.InstagramFollow, UseBrandProfile = true },
            new CampaignEntry { EntryId = 2, CampaignId = CampaignId, EntryType = (int)EntryActionType.VisitPage, UseBrandProfile = true });

        var updated = _sut.Update(UpdateDto(BrandB), Owner);

        Assert.Equal(BrandB, updated.BrandId);
    }

    [Fact]
    public void Update_ShouldThrowUrlNotFromBrand_WhenAContentLinkOfTheOldBrandDoesNotBelongToTheNewOne()
    {
        GivenStoredCampaign(BrandA);
        GivenEntries(new CampaignEntry
        {
            EntryId = 1, CampaignId = CampaignId, EntryType = (int)EntryActionType.VisitPage,
            TargetUrl = "https://marca-a.com/promo"
        });

        var ex = Assert.Throws<DomainValidationException>(() => _sut.Update(UpdateDto(BrandB), Owner));

        Assert.Equal(BrandCodes.URL_NOT_FROM_BRAND, ex.Code);
        _campaignRepo.Verify(r => r.Update(It.IsAny<Campaign>()), Times.Never);
    }

    [Fact]
    public void Update_ShouldIgnoreLegacyLinksThatDidNotBelongToTheOldBrand()
    {
        // Legacy entries (before the brands) are only validated when edited.
        GivenStoredCampaign(BrandA);
        GivenEntries(new CampaignEntry
        {
            EntryId = 1, CampaignId = CampaignId, EntryType = (int)EntryActionType.VisitPage,
            TargetUrl = "https://qualquer-site.com"
        });

        var updated = _sut.Update(UpdateDto(BrandB), Owner);

        Assert.Equal(BrandB, updated.BrandId);
    }

    [Fact]
    public void Update_ShouldNotRevalidateEntries_WhenBrandDoesNotChange()
    {
        GivenStoredCampaign(BrandB);
        GivenEntries(new CampaignEntry
        {
            EntryId = 1, CampaignId = CampaignId, EntryType = (int)EntryActionType.TikTok, UseBrandProfile = true
        });

        var updated = _sut.Update(UpdateDto(BrandB), Owner);

        Assert.Equal(BrandB, updated.BrandId);
    }

    // ---------- duplicate ----------

    [Fact]
    public void Duplicate_ShouldKeepTheBrand_AndNotCopyTheLegacyLogo()
    {
        GivenStoredCampaign(BrandA, isPublished: true, logoImage: LegacyLogo);

        var copy = _sut.Duplicate(CampaignId, Owner);

        _campaignRepo.Verify(r => r.Insert(It.Is<Campaign>(c =>
            c.BrandId == BrandA && c.LogoImage == null && !c.IsPublished && c.UserId == Owner)), Times.Once);
        Assert.Equal(BrandA, copy.BrandId);
        Assert.Equal("Marca A", copy.Brand.Name);
        Assert.Equal(Cdn + BrandALogo, copy.LogoImageUrl);
        Assert.True(copy.CanChangeBrand);
    }

    [Fact]
    public void Duplicate_ShouldFollowTheBrandLogo_WhenSourceHasNoLegacyLogo()
    {
        GivenStoredCampaign(BrandA);

        var copy = _sut.Duplicate(CampaignId, Owner);

        _campaignRepo.Verify(r => r.Insert(It.Is<Campaign>(c => c.BrandId == BrandA && c.LogoImage == null)), Times.Once);
        Assert.Equal(Cdn + BrandALogo, copy.LogoImageUrl);
    }

    // ---------- canChangeBrand ----------

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, false)]
    public void GetById_ShouldTellWhetherTheBrandCanChange(bool isPublished, bool hasParticipants, bool expected)
    {
        GivenStoredCampaign(BrandA, isPublished, hasParticipants);

        Assert.Equal(expected, _sut.GetById(CampaignId, Owner).CanChangeBrand);
    }

    [Fact]
    public void ListByUser_ShouldTellWhetherTheBrandCanChange_AndCarryTheBrandSummary()
    {
        _campaignRepo.Setup(r => r.ListByUser(Owner)).Returns(new List<Campaign>
        {
            new() { CampaignId = 1, UserId = Owner, Title = "Rascunho", BrandId = BrandA },
            new() { CampaignId = 2, UserId = Owner, Title = "Publicada", BrandId = BrandB, IsPublished = true },
            new() { CampaignId = 3, UserId = Owner, Title = "Com participantes", BrandId = BrandA },
            new() { CampaignId = 4, UserId = Owner, Title = "Legado" }
        });
        _campaignRepo.Setup(r => r.ListIdsWithParticipants(Owner)).Returns(new HashSet<long> { 3 });

        var list = _sut.ListByUser(Owner).ToDictionary(c => c.CampaignId);

        Assert.True(list[1].CanChangeBrand);
        Assert.False(list[2].CanChangeBrand);
        Assert.False(list[3].CanChangeBrand);
        Assert.Equal("Marca A", list[1].Brand.Name);
        Assert.Equal("Marca B", list[2].Brand.Name);
        Assert.Null(list[4].Brand);
    }

    [Fact]
    public void GetBySlug_ShouldNeverSayTheBrandCanChange()
    {
        var campaign = GivenStoredCampaign(BrandA);
        _campaignRepo.Setup(r => r.GetBySlug("campanha")).Returns(campaign);

        Assert.False(_sut.GetBySlug("campanha").CanChangeBrand);
    }

    // ---------- logoImageUrl = brand logo only (feature 015) ----------

    [Fact]
    public void GetById_ShouldUseTheBrandLogo_EvenWhenALegacyCampaignLogoIsStored()
    {
        GivenStoredCampaign(BrandA, logoImage: LegacyLogo);

        var dto = _sut.GetById(CampaignId, Owner);

        Assert.Equal(Cdn + BrandALogo, dto.LogoImageUrl);
        Assert.Equal(Cdn + BrandALogo, dto.Brand.LogoImageUrl);
        Assert.Null(dto.LogoImage);
    }

    [Fact]
    public void GetById_ShouldUseTheBrandLogo_WhenCampaignHasNoLegacyLogo()
    {
        GivenStoredCampaign(BrandA);

        Assert.Equal(Cdn + BrandALogo, _sut.GetById(CampaignId, Owner).LogoImageUrl);
    }

    [Fact]
    public void GetById_ShouldFollowTheCurrentBrandLogo_WhenTheBrandChangesItsLogo()
    {
        GivenStoredCampaign(BrandA);
        _brandA.LogoImage = "campaigns/1/brand-a-v2.png";

        Assert.Equal(Cdn + "campaigns/1/brand-a-v2.png", _sut.GetById(CampaignId, Owner).LogoImageUrl);
    }

    [Fact]
    public void GetById_ShouldHaveNoLogo_WhenNeitherCampaignNorBrandHasOne()
    {
        GivenStoredCampaign(BrandA);
        _brandA.LogoImage = null;

        var dto = _sut.GetById(CampaignId, Owner);

        Assert.Null(dto.LogoImageUrl);
        Assert.Null(dto.Brand.LogoImageUrl);
    }

    [Fact]
    public void GetById_ShouldHaveNoLogo_WhenTheBrandHasNoLogo_EvenWithALegacyLogoStored()
    {
        GivenStoredCampaign(BrandA, logoImage: LegacyLogo);
        _brandA.LogoImage = null;

        var dto = _sut.GetById(CampaignId, Owner);

        Assert.Null(dto.LogoImageUrl);
        Assert.Null(dto.LogoImage);
        Assert.Equal("Marca A", dto.Brand.Name);
    }

    [Fact]
    public void ListByUser_ShouldUseTheBrandLogo_AndDiscardTheLegacyLogo()
    {
        _campaignRepo.Setup(r => r.ListByUser(Owner)).Returns(new List<Campaign>
        {
            new() { CampaignId = 1, UserId = Owner, Title = "Com legado", BrandId = BrandA, LogoImage = LegacyLogo },
            new() { CampaignId = 2, UserId = Owner, Title = "Legado sem marca", LogoImage = LegacyLogo }
        });
        _campaignRepo.Setup(r => r.ListIdsWithParticipants(Owner)).Returns(new HashSet<long>());

        var list = _sut.ListByUser(Owner).ToDictionary(c => c.CampaignId);

        Assert.Equal(Cdn + BrandALogo, list[1].LogoImageUrl);
        Assert.Null(list[1].LogoImage);
        Assert.Null(list[2].LogoImageUrl);
        Assert.Null(list[2].LogoImage);
    }

    [Fact]
    public void GetBySlug_ShouldUseTheBrandLogo_AndDiscardTheLegacyLogo()
    {
        var campaign = GivenStoredCampaign(BrandA, logoImage: LegacyLogo);
        _campaignRepo.Setup(r => r.GetBySlug("campanha")).Returns(campaign);

        var dto = _sut.GetBySlug("campanha");

        Assert.Equal(Cdn + BrandALogo, dto.LogoImageUrl);
        Assert.Null(dto.LogoImage);
    }

    [Fact]
    public void GetById_ShouldHaveNoLogoAndNoBrand_ForALegacyCampaignWithoutBrand()
    {
        GivenStoredCampaign(brandId: null, logoImage: LegacyLogo);

        var dto = _sut.GetById(CampaignId, Owner);

        Assert.Null(dto.Brand);
        Assert.Null(dto.LogoImageUrl);
        Assert.Null(dto.LogoImage);
    }

    [Fact]
    public void GetById_ShouldThrowNotFound_ForAnotherOwner()
    {
        GivenStoredCampaign(BrandA);

        Assert.Throws<NotFoundException>(() => _sut.GetById(CampaignId, OtherOwner));
    }
}
