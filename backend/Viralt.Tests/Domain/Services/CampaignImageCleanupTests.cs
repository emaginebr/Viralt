using Viralt.Tests.Helpers;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.Domain.Validators;
using Viralt.DTO.Campaign;
using Viralt.DTO.Storage;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T024 — image values of campaigns and prizes (data-model §4, research R7). The services run with
/// the real <see cref="CampaignImageCleanupService"/>; only the storage (<see cref="IImageAppService"/>)
/// and the repositories are mocked. Replaced or removed platform keys are deleted after the save
/// unless still referenced; legacy <c>http(s)</c> links are never deleted; invalid values give 400.
/// Feature 014 (research R5): the logo belongs to the brand — the campaign logo received is ignored, so
/// the replace/remove scenarios use the cover. Feature 015 (research R7): a stored legacy logo is
/// discarded by the next update (saved as null) and its file released like any removed image.
/// </summary>
public class CampaignImageCleanupTests
{
    private const long Owner = 42;
    private const long OtherOwner = 7;
    private const long CampaignId = 100;
    private const long PrizeId = 500;
    private const long BrandId = 9;

    private const string OldLogo = "campaigns/42/aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.png";
    private const string NewLogo = "campaigns/42/bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb.webp";
    private const string TopKey = "campaigns/42/cccccccccccccccccccccccccccccccc.jpg";
    private const string BgKey = "campaigns/42/dddddddddddddddddddddddddddddddd.gif";
    private const string OtherOwnerKey = "campaigns/7/eeeeeeeeeeeeeeeeeeeeeeeeeeeeeeee.png";
    private const string LegacyLink = "https://emagine.s3.amazonaws.com/viralt/old-logo.png";
    private const string NewLink = "https://example.com/hotlink.png";

    private readonly Mock<ICampaignRepository<Campaign>> _campaignRepo = new();
    private readonly Mock<IBrandRepository<Brand>> _brandRepo = new();
    private readonly Mock<ICampaignEntryRepository<CampaignEntry>> _entryRepo = new();
    private readonly Mock<IPrizeRepository<Prize>> _prizeRepo = new();
    private readonly Mock<IImageAppService> _image = new();
    private readonly CampaignImageCleanupService _cleanup;

    public CampaignImageCleanupTests()
    {
        _campaignRepo.Setup(r => r.Insert(It.IsAny<Campaign>())).Returns<Campaign>(c => { c.CampaignId = 999; return c; });
        _campaignRepo.Setup(r => r.Update(It.IsAny<Campaign>())).Returns<Campaign>(c => c);
        _prizeRepo.Setup(r => r.Insert(It.IsAny<Prize>())).Returns<Prize>(p => p);
        _prizeRepo.Setup(r => r.Update(It.IsAny<Prize>())).Returns<Prize>(p => p);
        _entryRepo.Setup(r => r.ListEntries(It.IsAny<long>())).Returns(new List<CampaignEntry>());
        _image.Setup(s => s.DeleteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _brandRepo.Setup(r => r.GetById(BrandId)).Returns(new Brand { BrandId = BrandId, UserId = Owner, Name = "Marca" });
        _cleanup = new CampaignImageCleanupService(_image.Object, _campaignRepo.Object, NullLogger<CampaignImageCleanupService>.Instance);
    }

    private CampaignService CampaignSut() =>
        new(_campaignRepo.Object, _brandRepo.Object, _entryRepo.Object, ConfirmedUserRepository.Create(), _image.Object, _cleanup, new CampaignValidator(), TestPlans.Unlimited());

    private PrizeService PrizeSut() => new(_prizeRepo.Object, _campaignRepo.Object, _image.Object, _cleanup);

    private void GivenStoredCampaign(string logo = null, string top = null, string bg = null) =>
        _campaignRepo.Setup(r => r.GetById(CampaignId)).Returns(() => new Campaign
        {
            CampaignId = CampaignId,
            UserId = Owner,
            Title = "Campanha",
            Slug = "campanha",
            BrandId = BrandId,
            LogoImage = logo,
            TopImage = top,
            BgImage = bg
        });

    private void GivenStoredPrize(string image) =>
        _prizeRepo.Setup(r => r.GetById(PrizeId)).Returns(() => new Prize { PrizeId = PrizeId, CampaignId = CampaignId, Title = "Prêmio", Image = image });

    private static CampaignInfo CampaignDto(string logo = null, string top = null, string bg = null) => new()
    {
        CampaignId = CampaignId,
        Title = "Campanha",
        Slug = "campanha",
        BrandId = BrandId,
        LogoImage = logo,
        TopImage = top,
        BgImage = bg
    };

    private static PrizeUpdateInfo PrizeDto(string image) =>
        new() { PrizeId = PrizeId, CampaignId = CampaignId, Title = "Prêmio", Image = image };

    private void VerifyDeleted(string key) =>
        _image.Verify(s => s.DeleteAsync(key, It.IsAny<CancellationToken>()), Times.Once);

    private void VerifyNothingDeleted() =>
        _image.Verify(s => s.DeleteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);

    private static void AssertInvalidImage(Action act)
    {
        var ex = Assert.Throws<DomainValidationException>(act);
        Assert.Equal("Imagem inválida: envie um arquivo", ex.Message);
    }

    // ---------- campaign: replace / remove ----------

    [Fact]
    public void Update_ShouldDiscardLegacyLogoAndReleaseItsFile_WhenAnotherLogoIsSent()
    {
        GivenStoredCampaign(logo: OldLogo, top: TopKey, bg: BgKey);

        var updated = CampaignSut().Update(CampaignDto(logo: NewLogo, top: TopKey, bg: BgKey), Owner);

        Assert.Null(updated.LogoImage);
        _campaignRepo.Verify(r => r.Update(It.Is<Campaign>(c => c.LogoImage == null)), Times.Once);
        VerifyDeleted(OldLogo);
        _image.Verify(s => s.DeleteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Update_ShouldDeleteOldCover_WhenCoverIsReplaced()
    {
        GivenStoredCampaign(top: TopKey, bg: BgKey);

        var updated = CampaignSut().Update(CampaignDto(top: NewLogo, bg: BgKey), Owner);

        Assert.Equal(NewLogo, updated.TopImage);
        VerifyDeleted(TopKey);
        _image.Verify(s => s.DeleteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Update_ShouldDeleteAfterSave_WhenCoverIsReplaced()
    {
        // Arrange: the delete must only happen once the change is persisted
        GivenStoredCampaign(top: TopKey);
        var sequence = new List<string>();
        _campaignRepo.Setup(r => r.Update(It.IsAny<Campaign>())).Returns<Campaign>(c => { sequence.Add("update"); return c; });
        _image.Setup(s => s.DeleteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback(() => sequence.Add("delete")).Returns(Task.CompletedTask);

        // Act
        CampaignSut().Update(CampaignDto(top: NewLogo), Owner);

        // Assert
        Assert.Equal(new[] { "update", "delete" }, sequence);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Update_ShouldDeleteImages_WhenTheyAreRemoved(string empty)
    {
        GivenStoredCampaign(logo: OldLogo, top: TopKey, bg: BgKey);

        var updated = CampaignSut().Update(CampaignDto(logo: empty, top: empty, bg: empty), Owner);

        // Cover and background are removed; the legacy logo is discarded too (feature 015).
        Assert.Null(updated.LogoImage);
        VerifyDeleted(TopKey);
        VerifyDeleted(BgKey);
        VerifyDeleted(OldLogo);
    }

    [Fact]
    public void Update_ShouldNotDeleteAnything_WhenImagesAreKept()
    {
        GivenStoredCampaign(top: TopKey, bg: BgKey);

        CampaignSut().Update(CampaignDto(logo: OldLogo, top: TopKey, bg: BgKey), Owner);

        VerifyNothingDeleted();
    }

    [Fact]
    public void Update_ShouldDeleteOnlyCover_WhenOnlyCoverIsReplaced()
    {
        GivenStoredCampaign(top: TopKey, bg: BgKey);

        CampaignSut().Update(CampaignDto(logo: OldLogo, top: NewLogo, bg: BgKey), Owner);

        VerifyDeleted(TopKey);
        _image.Verify(s => s.DeleteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    // ---------- campaign: legacy links ----------

    [Fact]
    public void Update_ShouldNeverDeleteLegacyLink_WhenItIsReplacedByUpload()
    {
        GivenStoredCampaign(top: LegacyLink);

        var updated = CampaignSut().Update(CampaignDto(top: NewLogo), Owner);

        Assert.Equal(NewLogo, updated.TopImage);
        VerifyNothingDeleted();
    }

    [Fact]
    public void Update_ShouldNeverDeleteLegacyLink_WhenItIsRemoved()
    {
        GivenStoredCampaign(logo: LegacyLink);

        CampaignSut().Update(CampaignDto(logo: ""), Owner);

        VerifyNothingDeleted();
    }

    [Fact]
    public void Update_ShouldKeepLegacyLink_WhenItIsSentUnchanged()
    {
        GivenStoredCampaign(logo: LegacyLink, top: LegacyLink, bg: LegacyLink);

        var updated = CampaignSut().Update(CampaignDto(logo: LegacyLink, top: LegacyLink, bg: LegacyLink), Owner);

        // The legacy logo link is discarded (feature 015) but, being a link, never deleted.
        Assert.Null(updated.LogoImage);
        _campaignRepo.Verify(r => r.Update(It.Is<Campaign>(c => c.LogoImage == null && c.TopImage == LegacyLink && c.BgImage == LegacyLink)), Times.Once);
        VerifyNothingDeleted();
    }

    // ---------- campaign: invalid values (400) ----------

    [Fact]
    public void Update_ShouldThrowInvalidImage_WhenKeyBelongsToAnotherUser()
    {
        GivenStoredCampaign(top: TopKey);

        AssertInvalidImage(() => CampaignSut().Update(CampaignDto(top: OtherOwnerKey), Owner));

        _campaignRepo.Verify(r => r.Update(It.IsAny<Campaign>()), Times.Never);
        VerifyNothingDeleted();
    }

    [Theory]
    [InlineData(NewLink)]
    [InlineData("http://example.com/x.png")]
    public void Update_ShouldThrowInvalidImage_WhenNewLinkIsSent(string link)
    {
        GivenStoredCampaign(top: LegacyLink);

        AssertInvalidImage(() => CampaignSut().Update(CampaignDto(top: link), Owner));

        _campaignRepo.Verify(r => r.Update(It.IsAny<Campaign>()), Times.Never);
    }

    [Theory]
    [InlineData("top")]
    [InlineData("bg")]
    public void Update_ShouldThrowInvalidImage_WhenCoverOrBackgroundIsInvalid(string field)
    {
        GivenStoredCampaign();
        var dto = field == "top" ? CampaignDto(top: OtherOwnerKey) : CampaignDto(bg: NewLink);

        AssertInvalidImage(() => CampaignSut().Update(dto, Owner));
    }

    [Fact]
    public void Insert_ShouldThrowInvalidImage_WhenKeyBelongsToAnotherUser()
    {
        var dto = CampaignDto(top: OtherOwnerKey);
        dto.CampaignId = 0;

        AssertInvalidImage(() => CampaignSut().Insert(dto, Owner));

        _campaignRepo.Verify(r => r.Insert(It.IsAny<Campaign>()), Times.Never);
    }

    [Fact]
    public void Insert_ShouldThrowInvalidImage_WhenLinkIsSent()
    {
        var dto = CampaignDto(bg: NewLink);
        dto.CampaignId = 0;

        AssertInvalidImage(() => CampaignSut().Insert(dto, Owner));
    }

    [Fact]
    public void Insert_ShouldAcceptKeysOfCurrentUser()
    {
        var dto = CampaignDto(logo: OldLogo, top: TopKey, bg: BgKey);
        dto.CampaignId = 0;

        var created = CampaignSut().Insert(dto, Owner);

        // Feature 014: a new campaign never stores a logo (it belongs to the brand).
        Assert.Null(created.LogoImage);
        Assert.Equal(TopKey, created.TopImage);
        Assert.Equal(BgKey, created.BgImage);
        VerifyNothingDeleted();
    }

    // ---------- campaign: shared keys, failures, delete, duplicate ----------

    [Fact]
    public void Update_ShouldKeepSharedKey_WhenItIsStillReferencedByAnotherCampaign()
    {
        GivenStoredCampaign(top: TopKey);
        _campaignRepo.Setup(r => r.IsImageReferenced(TopKey)).Returns(true);

        CampaignSut().Update(CampaignDto(top: NewLogo), Owner);

        _campaignRepo.Verify(r => r.IsImageReferenced(TopKey), Times.Once);
        VerifyNothingDeleted();
    }

    [Fact]
    public void Update_ShouldStillSave_WhenStorageDeleteFails()
    {
        GivenStoredCampaign(top: TopKey);
        _image.Setup(s => s.DeleteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new S3StorageException("boom"));

        var updated = CampaignSut().Update(CampaignDto(top: NewLogo), Owner);

        Assert.Equal(NewLogo, updated.TopImage);
        _campaignRepo.Verify(r => r.Update(It.IsAny<Campaign>()), Times.Once);
    }

    [Fact]
    public void Update_ShouldContinueCleanup_WhenOneDeleteFails()
    {
        GivenStoredCampaign(top: TopKey, bg: BgKey);
        _image.Setup(s => s.DeleteAsync(TopKey, It.IsAny<CancellationToken>())).ThrowsAsync(new S3StorageException("boom"));

        CampaignSut().Update(CampaignDto(), Owner);

        VerifyDeleted(BgKey);
    }

    [Fact]
    public void Delete_ShouldDeleteLogoCoverAndBackground()
    {
        GivenStoredCampaign(logo: OldLogo, top: TopKey, bg: BgKey);

        CampaignSut().Delete(CampaignId, Owner);

        _campaignRepo.Verify(r => r.Delete(CampaignId), Times.Once);
        VerifyDeleted(OldLogo);
        VerifyDeleted(TopKey);
        VerifyDeleted(BgKey);
    }

    [Fact]
    public void Delete_ShouldNotDeleteLegacyLinks()
    {
        GivenStoredCampaign(logo: LegacyLink, top: LegacyLink);

        CampaignSut().Delete(CampaignId, Owner);

        _campaignRepo.Verify(r => r.Delete(CampaignId), Times.Once);
        VerifyNothingDeleted();
    }

    [Fact]
    public void Delete_ShouldThrowNotFoundAndDeleteNothing_WhenCampaignBelongsToAnotherOwner()
    {
        GivenStoredCampaign(logo: OldLogo);

        Assert.Throws<NotFoundException>(() => CampaignSut().Delete(CampaignId, OtherOwner));

        _campaignRepo.Verify(r => r.Delete(It.IsAny<long>()), Times.Never);
        VerifyNothingDeleted();
    }

    [Fact]
    public void Duplicate_ShouldCopyImageValuesWithoutValidation()
    {
        // Arrange: a legacy link would be refused on a regular insert
        GivenStoredCampaign(logo: LegacyLink, top: TopKey, bg: BgKey);

        // Act
        var copy = CampaignSut().Duplicate(CampaignId, Owner);

        // Assert
        // The legacy logo is not copied (feature 015): the copy shows the brand logo.
        _campaignRepo.Verify(r => r.Insert(It.Is<Campaign>(c =>
            c.LogoImage == null && c.TopImage == TopKey && c.BgImage == BgKey && c.UserId == Owner)), Times.Once);
        Assert.Null(copy.LogoImage);
        VerifyNothingDeleted();
    }

    [Fact]
    public void Update_ShouldNotDeleteKeySharedWithDuplicate_WhenItIsReplacedInOneOfThem()
    {
        // Arrange: duplicate shares TopKey; the repository still finds it in the copy
        GivenStoredCampaign(top: TopKey);
        CampaignSut().Duplicate(CampaignId, Owner);
        _campaignRepo.Setup(r => r.IsImageReferenced(TopKey)).Returns(true);

        // Act
        CampaignSut().Update(CampaignDto(top: NewLogo), Owner);

        // Assert
        VerifyNothingDeleted();
    }

    // ---------- prize ----------

    [Fact]
    public void PrizeUpdate_ShouldDeleteOldImage_WhenImageIsReplaced()
    {
        GivenStoredCampaign();
        GivenStoredPrize(OldLogo);

        var updated = PrizeSut().Update(PrizeDto(NewLogo), Owner);

        Assert.Equal(NewLogo, updated.Image);
        VerifyDeleted(OldLogo);
    }

    [Fact]
    public void PrizeUpdate_ShouldDeleteImage_WhenImageIsRemoved()
    {
        GivenStoredCampaign();
        GivenStoredPrize(OldLogo);

        PrizeSut().Update(PrizeDto(""), Owner);

        VerifyDeleted(OldLogo);
    }

    [Fact]
    public void PrizeUpdate_ShouldKeepLegacyLink_WhenItIsSentUnchanged()
    {
        GivenStoredCampaign();
        GivenStoredPrize(LegacyLink);

        var updated = PrizeSut().Update(PrizeDto(LegacyLink), Owner);

        Assert.Equal(LegacyLink, updated.Image);
        VerifyNothingDeleted();
    }

    [Fact]
    public void PrizeUpdate_ShouldNeverDeleteLegacyLink_WhenItIsReplaced()
    {
        GivenStoredCampaign();
        GivenStoredPrize(LegacyLink);

        PrizeSut().Update(PrizeDto(NewLogo), Owner);

        VerifyNothingDeleted();
    }

    [Fact]
    public void PrizeUpdate_ShouldThrowInvalidImage_WhenNewLinkIsSent()
    {
        GivenStoredCampaign();
        GivenStoredPrize(OldLogo);

        AssertInvalidImage(() => PrizeSut().Update(PrizeDto(NewLink), Owner));

        _prizeRepo.Verify(r => r.Update(It.IsAny<Prize>()), Times.Never);
        VerifyNothingDeleted();
    }

    [Fact]
    public void PrizeInsert_ShouldThrowInvalidImage_WhenKeyBelongsToAnotherUser()
    {
        GivenStoredCampaign();

        AssertInvalidImage(() => PrizeSut().Insert(new PrizeInsertInfo { CampaignId = CampaignId, Title = "Prêmio", Image = OtherOwnerKey }, Owner));

        _prizeRepo.Verify(r => r.Insert(It.IsAny<Prize>()), Times.Never);
    }

    [Fact]
    public void PrizeInsert_ShouldAcceptKeyOfCurrentUser()
    {
        GivenStoredCampaign();

        var created = PrizeSut().Insert(new PrizeInsertInfo { CampaignId = CampaignId, Title = "Prêmio", Image = NewLogo }, Owner);

        Assert.Equal(NewLogo, created.Image);
    }

    [Fact]
    public void PrizeDelete_ShouldDeleteImageOfRemovedPrize()
    {
        GivenStoredCampaign();
        GivenStoredPrize(OldLogo);

        PrizeSut().Delete(PrizeId, Owner);

        _prizeRepo.Verify(r => r.Delete(PrizeId), Times.Once);
        VerifyDeleted(OldLogo);
    }

    [Fact]
    public void PrizeDelete_ShouldNotDeleteLegacyLink()
    {
        GivenStoredCampaign();
        GivenStoredPrize(LegacyLink);

        PrizeSut().Delete(PrizeId, Owner);

        VerifyNothingDeleted();
    }

    // ---------- CampaignImageCleanupService ----------

    [Fact]
    public void DeleteUnreferenced_ShouldIgnoreEmptyLegacyAndForeignValues()
    {
        _cleanup.DeleteUnreferenced(new[] { null, "", LegacyLink, "users/42/x.png", "campaigns/42/../secret.png" });

        VerifyNothingDeleted();
        _campaignRepo.Verify(r => r.IsImageReferenced(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void DeleteUnreferenced_ShouldDeleteEachKeyOnce_WhenKeyIsRepeated()
    {
        _cleanup.DeleteUnreferenced(new[] { OldLogo, OldLogo });

        VerifyDeleted(OldLogo);
    }

    [Fact]
    public void DeleteUnreferenced_ShouldNotThrow_WhenReferenceLookupFails()
    {
        _campaignRepo.Setup(r => r.IsImageReferenced(OldLogo)).Throws(new InvalidOperationException("db down"));

        var ex = Record.Exception(() => _cleanup.DeleteUnreferenced(new[] { OldLogo, TopKey }));

        Assert.Null(ex);
        VerifyDeleted(TopKey);
    }

    [Fact]
    public void DeleteUnreferenced_ShouldDoNothing_WhenValuesAreNull()
    {
        var ex = Record.Exception(() => _cleanup.DeleteUnreferenced(null));

        Assert.Null(ex);
        VerifyNothingDeleted();
    }
}
