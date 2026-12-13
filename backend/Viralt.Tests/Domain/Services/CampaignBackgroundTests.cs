using Viralt.Tests.Helpers;
using System.Text.Json;
using Moq;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.Domain.Validators;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T036 — campaign background (feature 007, data-model §3, contracts/image-api.md): defaults
/// <see cref="BgImageMode.Cover"/> / <see cref="BgOverlay.Medium"/> on create, persistence of the
/// chosen mode and overlay, out-of-enum values refused by <see cref="CampaignValidator"/> (400) and
/// <c>BgImageUrl</c> resolved from the stored key or legacy link.
/// </summary>
public class CampaignBackgroundTests
{
    private const long Owner = 42;
    private const long CampaignId = 100;
    private const string BgKey = "campaigns/42/dddddddddddddddddddddddddddddddd.webp";
    private const string BgUrl = "https://cdn.example.com/viralt/campaigns/42/dddddddddddddddddddddddddddddddd.webp";
    private const string LegacyLink = "https://emagine.s3.amazonaws.com/viralt/fundo.png";

    private readonly Mock<ICampaignRepository<Campaign>> _campaignRepo = new();
    private readonly Mock<IBrandRepository<Brand>> _brandRepo = new();
    private readonly Mock<ICampaignEntryRepository<CampaignEntry>> _entryRepo = new();
    private readonly Mock<IImageAppService> _image = new();
    private readonly CampaignService _sut;
    private const long BrandId = 9;

    public CampaignBackgroundTests()
    {
        // Feature 014: every campaign belongs to a brand of its owner.
        _brandRepo.Setup(r => r.GetById(BrandId)).Returns(new Brand { BrandId = BrandId, UserId = Owner, Name = "Marca" });
        _campaignRepo.Setup(r => r.Insert(It.IsAny<Campaign>())).Returns<Campaign>(c => c);
        _campaignRepo.Setup(r => r.Update(It.IsAny<Campaign>())).Returns<Campaign>(c => c);
        _entryRepo.Setup(r => r.ListEntries(It.IsAny<long>())).Returns(new List<CampaignEntry>());
        // Contract of GetImageUrl: key → URL; http(s) → itself; empty → "".
        _image.Setup(s => s.GetImageUrl(It.IsAny<string>())).Returns<string>(v =>
            string.IsNullOrEmpty(v) ? string.Empty
            : v.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? v
            : "https://cdn.example.com/viralt/" + v);
        _sut = new CampaignService(_campaignRepo.Object, _brandRepo.Object, _entryRepo.Object, ConfirmedUserRepository.Create(), _image.Object,
            new Mock<ICampaignImageCleanupService>().Object, new CampaignValidator(), TestPlans.Unlimited());
    }

    private void GivenStoredCampaign(int mode, int overlay, string bg = null) =>
        _campaignRepo.Setup(r => r.GetById(CampaignId)).Returns(() => new Campaign
        {
            CampaignId = CampaignId,
            UserId = Owner,
            Title = "Campanha",
            Slug = "campanha",
            BrandId = BrandId,
            BgImage = bg,
            BgImageMode = mode,
            BgOverlay = overlay
        });

    private static CampaignInfo NewDto() => new() { Title = "Campanha", Slug = "campanha", BrandId = BrandId };

    // ---------- defaults ----------

    [Fact]
    public void Insert_ShouldUseCoverAndMedium_WhenBackgroundFieldsAreNotSet()
    {
        var created = _sut.Insert(NewDto(), Owner);

        Assert.Equal((int)BgImageMode.Cover, created.BgImageMode);
        Assert.Equal((int)BgOverlay.Medium, created.BgOverlay);
        _campaignRepo.Verify(r => r.Insert(It.Is<Campaign>(c => c.BgImageMode == 1 && c.BgOverlay == 2)), Times.Once);
    }

    [Fact]
    public void Insert_ShouldUseCoverAndMedium_WhenFieldsAreOmittedFromJson()
    {
        // Arrange: body as the API receives it, without bgImageMode / bgOverlay
        var dto = JsonSerializer.Deserialize<CampaignInfo>("{\"title\":\"Campanha\",\"slug\":\"campanha\",\"brandId\":9}")!;

        // Act
        _sut.Insert(dto, Owner);

        // Assert
        _campaignRepo.Verify(r => r.Insert(It.Is<Campaign>(c =>
            c.BgImageMode == (int)BgImageMode.Cover && c.BgOverlay == (int)BgOverlay.Medium)), Times.Once);
    }

    [Fact]
    public void Defaults_ShouldBeCoverAndMedium_OnDtoAndModel()
    {
        Assert.Equal(1, new CampaignInfo().BgImageMode);
        Assert.Equal(2, new CampaignInfo().BgOverlay);
        Assert.Equal(1, new Campaign().BgImageMode);
        Assert.Equal(2, new Campaign().BgOverlay);
    }

    [Fact]
    public void Enums_ShouldKeepFixedValues()
    {
        Assert.Equal(1, (int)BgImageMode.Cover);
        Assert.Equal(2, (int)BgImageMode.Tile);
        Assert.Equal(3, (int)BgImageMode.Fixed);
        Assert.Equal(0, (int)BgOverlay.None);
        Assert.Equal(1, (int)BgOverlay.Light);
        Assert.Equal(2, (int)BgOverlay.Medium);
        Assert.Equal(3, (int)BgOverlay.Strong);
    }

    // ---------- persistence ----------

    [Theory]
    [InlineData(BgImageMode.Cover, BgOverlay.None)]
    [InlineData(BgImageMode.Tile, BgOverlay.Light)]
    [InlineData(BgImageMode.Fixed, BgOverlay.Strong)]
    [InlineData(BgImageMode.Tile, BgOverlay.Medium)]
    public void Insert_ShouldPersistModeAndOverlay(BgImageMode mode, BgOverlay overlay)
    {
        var dto = NewDto();
        dto.BgImageMode = (int)mode;
        dto.BgOverlay = (int)overlay;

        var created = _sut.Insert(dto, Owner);

        Assert.Equal((int)mode, created.BgImageMode);
        Assert.Equal((int)overlay, created.BgOverlay);
        _campaignRepo.Verify(r => r.Insert(It.Is<Campaign>(c => c.BgImageMode == (int)mode && c.BgOverlay == (int)overlay)), Times.Once);
    }

    [Fact]
    public void Update_ShouldPersistFixedModeAndNoOverlay()
    {
        // Arrange: None (0) is a valid choice and must not fall back to the default
        GivenStoredCampaign(mode: 1, overlay: 2);
        var dto = NewDto();
        dto.CampaignId = CampaignId;
        dto.BgImageMode = (int)BgImageMode.Fixed;
        dto.BgOverlay = (int)BgOverlay.None;

        // Act
        var updated = _sut.Update(dto, Owner);

        // Assert
        Assert.Equal(3, updated.BgImageMode);
        Assert.Equal(0, updated.BgOverlay);
        _campaignRepo.Verify(r => r.Update(It.Is<Campaign>(c => c.BgImageMode == 3 && c.BgOverlay == 0)), Times.Once);
    }

    [Fact]
    public void GetById_ShouldReturnStoredModeAndOverlay()
    {
        GivenStoredCampaign(mode: 2, overlay: 0);

        var campaign = _sut.GetById(CampaignId, Owner);

        Assert.Equal((int)BgImageMode.Tile, campaign.BgImageMode);
        Assert.Equal((int)BgOverlay.None, campaign.BgOverlay);
    }

    [Fact]
    public void Duplicate_ShouldCopyModeAndOverlay()
    {
        GivenStoredCampaign(mode: 3, overlay: 1);

        _sut.Duplicate(CampaignId, Owner);

        _campaignRepo.Verify(r => r.Insert(It.Is<Campaign>(c => c.BgImageMode == 3 && c.BgOverlay == 1)), Times.Once);
    }

    // ---------- invalid enum values (400) ----------

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(-1)]
    [InlineData(99)]
    public void Insert_ShouldThrowValidation_WhenBgImageModeIsOutOfEnum(int mode)
    {
        var dto = NewDto();
        dto.BgImageMode = mode;

        var ex = Assert.Throws<DomainValidationException>(() => _sut.Insert(dto, Owner));

        Assert.Equal(CampaignService.INVALID_CAMPAIGN, ex.Message);
        Assert.Contains(CampaignValidator.BG_IMAGE_MODE_INVALID, ex.Errors);
        _campaignRepo.Verify(r => r.Insert(It.IsAny<Campaign>()), Times.Never);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    [InlineData(10)]
    public void Insert_ShouldThrowValidation_WhenBgOverlayIsOutOfEnum(int overlay)
    {
        var dto = NewDto();
        dto.BgOverlay = overlay;

        var ex = Assert.Throws<DomainValidationException>(() => _sut.Insert(dto, Owner));

        Assert.Contains(CampaignValidator.BG_OVERLAY_INVALID, ex.Errors);
        _campaignRepo.Verify(r => r.Insert(It.IsAny<Campaign>()), Times.Never);
    }

    [Fact]
    public void Update_ShouldThrowValidation_WhenBgValuesAreOutOfEnum()
    {
        GivenStoredCampaign(mode: 1, overlay: 2);
        var dto = NewDto();
        dto.CampaignId = CampaignId;
        dto.BgImageMode = 7;
        dto.BgOverlay = 7;

        var ex = Assert.Throws<DomainValidationException>(() => _sut.Update(dto, Owner));

        Assert.Contains(CampaignValidator.BG_IMAGE_MODE_INVALID, ex.Errors);
        Assert.Contains(CampaignValidator.BG_OVERLAY_INVALID, ex.Errors);
        _campaignRepo.Verify(r => r.Update(It.IsAny<Campaign>()), Times.Never);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    [InlineData(3, 2)]
    [InlineData(1, 3)]
    public void Validator_ShouldAccept_WhenValuesAreInEnum(int mode, int overlay)
    {
        var result = new CampaignValidator().Validate(new CampaignInfo { BgImageMode = mode, BgOverlay = overlay });

        Assert.True(result.IsValid);
    }

    // ---------- BgImageUrl ----------

    [Fact]
    public void GetById_ShouldResolveBgImageUrl_WhenBackgroundIsPlatformKey()
    {
        GivenStoredCampaign(mode: 1, overlay: 2, bg: BgKey);

        var campaign = _sut.GetById(CampaignId, Owner);

        Assert.Equal(BgKey, campaign.BgImage);
        Assert.Equal(BgUrl, campaign.BgImageUrl);
    }

    [Fact]
    public void GetById_ShouldReturnLegacyLinkAsBgImageUrl_WhenBackgroundIsLegacy()
    {
        GivenStoredCampaign(mode: 1, overlay: 2, bg: LegacyLink);

        var campaign = _sut.GetById(CampaignId, Owner);

        Assert.Equal(LegacyLink, campaign.BgImageUrl);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void GetById_ShouldReturnNullBgImageUrl_WhenBackgroundIsEmpty(string bg)
    {
        GivenStoredCampaign(mode: 1, overlay: 2, bg: bg);

        var campaign = _sut.GetById(CampaignId, Owner);

        Assert.Null(campaign.BgImageUrl);
    }

    [Fact]
    public void Insert_ShouldReturnResolvedBgImageUrl_WhenBackgroundKeyIsSaved()
    {
        var dto = NewDto();
        dto.BgImage = BgKey;

        var created = _sut.Insert(dto, Owner);

        Assert.Equal(BgUrl, created.BgImageUrl);
    }

    [Fact]
    public void BgImageUrl_ShouldBeSerializedAsCamelCase()
    {
        var json = JsonSerializer.Serialize(new CampaignInfo { BgImageUrl = BgUrl, BgImageMode = 3, BgOverlay = 0 });

        Assert.Contains("\"bgImageUrl\":\"" + BgUrl + "\"", json);
        Assert.Contains("\"bgImageMode\":3", json);
        Assert.Contains("\"bgOverlay\":0", json);
    }
}
