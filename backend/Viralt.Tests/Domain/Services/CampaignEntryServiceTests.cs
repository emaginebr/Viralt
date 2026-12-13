using Moq;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.Domain.Validators;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.Repository;

using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T022 (feature 008) — rules of <see cref="CampaignEntryService"/> that need the campaign: an
/// AddToCalendar entry without <c>eventEndAt</c> requires the campaign <c>endTime</c> (insert and update,
/// HTTP 400 with <see cref="CampaignEntryValidator.EVENT_END_REQUIRED"/>), and the organizer list keeps
/// the private <c>entryValue</c>.
/// </summary>
public class CampaignEntryServiceTests
{
    private const long Owner = 1;
    private const long OtherOwner = 2;
    private const long CampaignId = 100;
    private const long EntryId = 45;

    private readonly Mock<ICampaignEntryRepository<CampaignEntry>> _entryRepo = new();
    private readonly Mock<ICampaignRepository<Campaign>> _campaignRepo = new();
    private readonly CampaignEntryService _sut;

    public CampaignEntryServiceTests()
    {
        _entryRepo.Setup(r => r.Insert(It.IsAny<CampaignEntry>())).Returns<CampaignEntry>(e => e);
        _entryRepo.Setup(r => r.Update(It.IsAny<CampaignEntry>())).Returns<CampaignEntry>(e => e);
        _entryRepo.Setup(r => r.GetById(EntryId))
            .Returns(new CampaignEntry { EntryId = EntryId, CampaignId = CampaignId, EntryType = (int)EntryActionType.AddToCalendar });
        _sut = new CampaignEntryService(_entryRepo.Object, _campaignRepo.Object, new CampaignEntryValidator(), TestPlans.Unlimited());
    }

    private void GivenCampaign(DateTime? endTime) =>
        _campaignRepo.Setup(r => r.GetById(CampaignId))
            .Returns(new Campaign { CampaignId = CampaignId, UserId = Owner, Title = "Campanha", Slug = "campanha", EndTime = endTime });

    private static CampaignEntryDefinitionInfo Calendar(DateTime? eventEndAt = null, long entryId = 0) => new()
    {
        EntryId = entryId,
        CampaignId = CampaignId,
        EntryType = (int)EntryActionType.AddToCalendar,
        Title = "Adicione à agenda",
        Entries = 2,
        EventEndAt = eventEndAt
    };

    [Fact]
    public void Insert_ShouldThrowValidation_WhenCalendarHasNoEventEndAndCampaignHasNoEndTime()
    {
        GivenCampaign(endTime: null);

        var ex = Assert.Throws<DomainValidationException>(() => _sut.Insert(Calendar(), Owner));

        Assert.Equal(CampaignEntryService.INVALID_ENTRY, ex.Message);
        Assert.Equal(new[] { CampaignEntryValidator.EVENT_END_REQUIRED }, ex.Errors);
        _entryRepo.Verify(r => r.Insert(It.IsAny<CampaignEntry>()), Times.Never);
    }

    [Fact]
    public void Insert_ShouldSave_WhenCalendarHasNoEventEndButCampaignHasEndTime()
    {
        GivenCampaign(endTime: new DateTime(2026, 12, 31, 23, 0, 0));

        var saved = _sut.Insert(Calendar(), Owner);

        Assert.Equal((int)EntryActionType.AddToCalendar, saved.EntryType);
        _entryRepo.Verify(r => r.Insert(It.IsAny<CampaignEntry>()), Times.Once);
    }

    [Fact]
    public void Insert_ShouldSave_WhenCalendarHasEventEnd()
    {
        GivenCampaign(endTime: null);

        var saved = _sut.Insert(Calendar(eventEndAt: new DateTime(2026, 12, 20, 22, 0, 0)), Owner);

        Assert.NotNull(saved.EventEndAt);
    }

    [Fact]
    public void Update_ShouldThrowValidation_WhenCalendarHasNoEventEndAndCampaignHasNoEndTime()
    {
        GivenCampaign(endTime: null);

        var ex = Assert.Throws<DomainValidationException>(() => _sut.Update(Calendar(entryId: EntryId), Owner));

        Assert.Contains(CampaignEntryValidator.EVENT_END_REQUIRED, ex.Errors);
        _entryRepo.Verify(r => r.Update(It.IsAny<CampaignEntry>()), Times.Never);
    }

    [Fact]
    public void Insert_ShouldReportValidatorAndCalendarErrorsTogether_WhenSeveralRulesFail()
    {
        GivenCampaign(endTime: null);
        var dto = Calendar();
        dto.EntryLabel = new string('t', CampaignEntryValidator.EVENT_TITLE_MAX_LENGTH + 1);

        var ex = Assert.Throws<DomainValidationException>(() => _sut.Insert(dto, Owner));

        Assert.Contains(CampaignEntryValidator.EVENT_TITLE_TOO_LONG, ex.Errors);
        Assert.Contains(CampaignEntryValidator.EVENT_END_REQUIRED, ex.Errors);
    }

    [Fact]
    public void Insert_ShouldNotRequireCampaignEnd_WhenTypeIsNotCalendar()
    {
        GivenCampaign(endTime: null);
        var dto = new CampaignEntryDefinitionInfo
        {
            CampaignId = CampaignId,
            EntryType = (int)EntryActionType.SecretCode,
            Title = "Código do vídeo",
            Entries = 3,
            EntryValue = "VIRALT2026"
        };

        var saved = _sut.Insert(dto, Owner);

        Assert.Equal("VIRALT2026", saved.EntryValue);
    }

    [Fact]
    public void Insert_ShouldThrowNotFound_WhenCampaignBelongsToAnotherOwner()
    {
        GivenCampaign(endTime: null);

        Assert.Throws<NotFoundException>(() => _sut.Insert(Calendar(), OtherOwner));
    }

    [Fact]
    public void ListByCampaign_ShouldExposeSecretCodeToOwner()
    {
        GivenCampaign(endTime: null);
        _entryRepo.Setup(r => r.ListEntries(CampaignId)).Returns(new List<CampaignEntry>
        {
            new() { EntryId = 1, CampaignId = CampaignId, EntryType = (int)EntryActionType.SecretCode, EntryValue = "VIRALT2026", SortOrder = 1 }
        });

        var entry = Assert.Single(_sut.ListByCampaign(CampaignId, Owner));

        Assert.Equal("VIRALT2026", entry.EntryValue);
        Assert.Throws<NotFoundException>(() => _sut.ListByCampaign(CampaignId, OtherOwner));
    }
}
