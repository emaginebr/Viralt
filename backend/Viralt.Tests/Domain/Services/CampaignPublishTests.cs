using Viralt.Tests.Helpers;
using Moq;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Domain.Validators;
using Viralt.Domain.Interfaces.Services;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T020 — publishing requires at least one entry method (contracts/entry-methods-api.md §2). Only the
/// transition to published is checked; campaigns already published stay editable.
/// </summary>
public class CampaignPublishTests
{
    private const long Owner = 1;
    private const long OtherOwner = 2;
    private const long CampaignId = 100;
    private const long BrandId = 9;

    private readonly Mock<ICampaignRepository<Campaign>> _campaignRepo = new();
    private readonly Mock<IBrandRepository<Brand>> _brandRepo = new();
    private readonly Mock<ICampaignEntryRepository<CampaignEntry>> _entryRepo = new();
    private readonly CampaignService _sut;

    public CampaignPublishTests()
    {
        _campaignRepo.Setup(r => r.Insert(It.IsAny<Campaign>())).Returns<Campaign>(c => c);
        _campaignRepo.Setup(r => r.Update(It.IsAny<Campaign>())).Returns<Campaign>(c => c);
        _entryRepo.Setup(r => r.ListEntries(It.IsAny<long>())).Returns(new List<CampaignEntry>());
        // Feature 014: every new campaign belongs to a brand of its owner.
        _brandRepo.Setup(r => r.GetById(BrandId)).Returns(new Brand { BrandId = BrandId, UserId = Owner, Name = "Marca" });
        _sut = new CampaignService(_campaignRepo.Object, _brandRepo.Object, _entryRepo.Object, ConfirmedUserRepository.Create(), new Mock<IImageAppService>().Object, new Mock<ICampaignImageCleanupService>().Object, new CampaignValidator(), TestPlans.Unlimited());
    }

    private void GivenStoredCampaign(bool isPublished) =>
        _campaignRepo.Setup(r => r.GetById(CampaignId))
            .Returns(new Campaign { CampaignId = CampaignId, UserId = Owner, Title = "Campanha", Slug = "campanha", IsPublished = isPublished });

    private void GivenEntries(int count) =>
        _entryRepo.Setup(r => r.ListEntries(CampaignId))
            .Returns(Enumerable.Range(1, count)
                .Select(i => new CampaignEntry { EntryId = i, CampaignId = CampaignId, EntryType = (int)EntryActionType.VisitPage })
                .ToList());

    private static CampaignInfo Dto(bool isPublished) =>
        new() { CampaignId = CampaignId, Title = "Campanha", Slug = "campanha", IsPublished = isPublished, BrandId = BrandId };

    [Fact]
    public void Insert_ShouldThrowValidation_WhenCampaignIsCreatedPublished()
    {
        var dto = Dto(isPublished: true);
        dto.CampaignId = 0;

        var ex = Assert.Throws<DomainValidationException>(() => _sut.Insert(dto, Owner));

        Assert.Equal(CampaignService.PUBLISH_WITHOUT_ENTRIES, ex.Message);
        _campaignRepo.Verify(r => r.Insert(It.IsAny<Campaign>()), Times.Never);
    }

    [Fact]
    public void Insert_ShouldCreateCampaign_WhenNotPublished()
    {
        var dto = Dto(isPublished: false);
        dto.CampaignId = 0;

        var created = _sut.Insert(dto, Owner);

        Assert.False(created.IsPublished);
        _campaignRepo.Verify(r => r.Insert(It.Is<Campaign>(c => !c.IsPublished && c.UserId == Owner)), Times.Once);
    }

    [Fact]
    public void Update_ShouldThrowValidation_WhenPublishingWithoutEntries()
    {
        GivenStoredCampaign(isPublished: false);
        GivenEntries(0);

        var ex = Assert.Throws<DomainValidationException>(() => _sut.Update(Dto(isPublished: true), Owner));

        Assert.Equal(CampaignService.PUBLISH_WITHOUT_ENTRIES, ex.Message);
        _campaignRepo.Verify(r => r.Update(It.IsAny<Campaign>()), Times.Never);
    }

    [Fact]
    public void Update_ShouldPublish_WhenCampaignHasAnEntry()
    {
        GivenStoredCampaign(isPublished: false);
        GivenEntries(1);

        var updated = _sut.Update(Dto(isPublished: true), Owner);

        Assert.True(updated.IsPublished);
        _campaignRepo.Verify(r => r.Update(It.Is<Campaign>(c => c.IsPublished)), Times.Once);
    }

    [Fact]
    public void Update_ShouldKeepEditable_WhenAlreadyPublishedCampaignHasNoEntries()
    {
        GivenStoredCampaign(isPublished: true);
        GivenEntries(0);
        var dto = Dto(isPublished: true);
        dto.Title = "Novo título";

        var updated = _sut.Update(dto, Owner);

        Assert.Equal("Novo título", updated.Title);
        _campaignRepo.Verify(r => r.Update(It.IsAny<Campaign>()), Times.Once);
    }

    [Fact]
    public void Update_ShouldSaveDraft_WhenUnpublishedCampaignWithoutEntriesStaysUnpublished()
    {
        GivenStoredCampaign(isPublished: false);
        GivenEntries(0);

        var updated = _sut.Update(Dto(isPublished: false), Owner);

        Assert.False(updated.IsPublished);
    }

    [Fact]
    public void Update_ShouldAllowUnpublishing_WhenCampaignHasNoEntries()
    {
        GivenStoredCampaign(isPublished: true);
        GivenEntries(0);

        var updated = _sut.Update(Dto(isPublished: false), Owner);

        Assert.False(updated.IsPublished);
    }

    [Fact]
    public void Update_ShouldThrowNotFound_WhenCampaignBelongsToAnotherOwner()
    {
        GivenStoredCampaign(isPublished: false);
        GivenEntries(1);

        Assert.Throws<NotFoundException>(() => _sut.Update(Dto(isPublished: true), OtherOwner));
    }

    // ---------- feature 008: AddToCalendar needs an end (T022) ----------

    private void GivenCalendarEntry(DateTime? eventEndAt) =>
        _entryRepo.Setup(r => r.ListEntries(CampaignId))
            .Returns(new List<CampaignEntry>
            {
                new() { EntryId = 1, CampaignId = CampaignId, EntryType = (int)EntryActionType.VisitPage, TargetUrl = "https://exemplo.com" },
                new() { EntryId = 2, CampaignId = CampaignId, EntryType = (int)EntryActionType.AddToCalendar, EventEndAt = eventEndAt }
            });

    [Fact]
    public void Update_ShouldThrowValidation_WhenPublishingCalendarWithoutEventEndAndCampaignEnd()
    {
        GivenStoredCampaign(isPublished: false);
        GivenCalendarEntry(eventEndAt: null);

        var ex = Assert.Throws<DomainValidationException>(() => _sut.Update(Dto(isPublished: true), Owner));

        Assert.Equal(CampaignService.PUBLISH_CALENDAR_WITHOUT_END, ex.Message);
        Assert.Contains(CampaignEntryValidator.EVENT_END_REQUIRED, ex.Errors);
        _campaignRepo.Verify(r => r.Update(It.IsAny<Campaign>()), Times.Never);
    }

    [Fact]
    public void Update_ShouldPublish_WhenCalendarHasNoEventEndButCampaignHasEndTime()
    {
        GivenStoredCampaign(isPublished: false);
        GivenCalendarEntry(eventEndAt: null);
        var dto = Dto(isPublished: true);
        dto.EndTime = new DateTime(2026, 12, 31, 23, 0, 0);

        Assert.True(_sut.Update(dto, Owner).IsPublished);
    }

    [Fact]
    public void Update_ShouldPublish_WhenCalendarHasEventEnd()
    {
        GivenStoredCampaign(isPublished: false);
        GivenCalendarEntry(eventEndAt: new DateTime(2026, 12, 20, 22, 0, 0));

        Assert.True(_sut.Update(Dto(isPublished: true), Owner).IsPublished);
    }

    [Fact]
    public void Update_ShouldSaveDraft_WhenUnpublishedCalendarHasNoEnd()
    {
        GivenStoredCampaign(isPublished: false);
        GivenCalendarEntry(eventEndAt: null);

        Assert.False(_sut.Update(Dto(isPublished: false), Owner).IsPublished);
    }
}
