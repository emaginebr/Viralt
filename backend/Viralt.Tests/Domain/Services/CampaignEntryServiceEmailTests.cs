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
/// T026 (feature 010, contracts/api.md §4) — <see cref="CampaignEntryService"/>: one confirm-e-mail
/// entry (50) and one invite-by-e-mail entry (51) per campaign; 51 keeps <c>referralLimit</c> (invites
/// that score). Mocked repositories, as in <see cref="CampaignEntryServiceLevel3Tests"/>.
/// </summary>
public class CampaignEntryServiceEmailTests
{
    private const long Owner = 1;
    private const long CampaignId = 100;
    private const long ExistingEntryId = 45;

    private readonly Mock<ICampaignEntryRepository<CampaignEntry>> _entryRepo = new();
    private readonly Mock<ICampaignRepository<Campaign>> _campaignRepo = new();
    private readonly List<CampaignEntry> _existing = new();
    private readonly CampaignEntryService _sut;

    public CampaignEntryServiceEmailTests()
    {
        _campaignRepo.Setup(r => r.GetById(CampaignId))
            .Returns(new Campaign { CampaignId = CampaignId, UserId = Owner, Title = "Campanha", Slug = "campanha" });
        _entryRepo.Setup(r => r.Insert(It.IsAny<CampaignEntry>())).Returns<CampaignEntry>(e => e);
        _entryRepo.Setup(r => r.Update(It.IsAny<CampaignEntry>())).Returns<CampaignEntry>(e => e);
        _entryRepo.Setup(r => r.ListEntries(CampaignId)).Returns(() => _existing);
        _entryRepo.Setup(r => r.GetById(It.IsAny<long>())).Returns<long>(id => _existing.FirstOrDefault(e => e.EntryId == id));
        _sut = new CampaignEntryService(_entryRepo.Object, _campaignRepo.Object, new CampaignEntryValidator(), TestPlans.Unlimited());
    }

    private void GivenEntry(EntryActionType type, long entryId = ExistingEntryId) =>
        _existing.Add(new CampaignEntry { EntryId = entryId, CampaignId = CampaignId, EntryType = (int)type, Title = "Existente", Entries = 1 });

    private static CampaignEntryDefinitionInfo Dto(EntryActionType type, long entryId = 0, Action<CampaignEntryDefinitionInfo> change = null)
    {
        var dto = new CampaignEntryDefinitionInfo
        {
            EntryId = entryId,
            CampaignId = CampaignId,
            EntryType = (int)type,
            Title = "Tarefa",
            Entries = 3
        };
        change?.Invoke(dto);
        return dto;
    }

    [Theory]
    [InlineData(EntryActionType.ConfirmEmail, CampaignEntryService.DUPLICATE_CONFIRM_EMAIL_ENTRY)]
    [InlineData(EntryActionType.EmailInvite, CampaignEntryService.DUPLICATE_INVITE_ENTRY)]
    public void Insert_ShouldRefuseSecondEntryOfTheType(EntryActionType type, string message)
    {
        GivenEntry(type);

        var ex = Assert.Throws<DomainValidationException>(() => _sut.Insert(Dto(type), Owner));

        Assert.Equal(CampaignEntryService.INVALID_ENTRY, ex.Message);
        Assert.Equal(new[] { message }, ex.Errors);
        _entryRepo.Verify(r => r.Insert(It.IsAny<CampaignEntry>()), Times.Never);
    }

    [Fact]
    public void DuplicateMessages_ShouldMatchTheContract()
    {
        Assert.Equal("entryType: a campanha já tem uma tarefa de confirmação de e-mail", CampaignEntryService.DUPLICATE_CONFIRM_EMAIL_ENTRY);
        Assert.Equal("entryType: a campanha já tem uma tarefa de convite por e-mail", CampaignEntryService.DUPLICATE_INVITE_ENTRY);
    }

    [Theory]
    [InlineData(EntryActionType.ConfirmEmail)]
    [InlineData(EntryActionType.EmailInvite)]
    public void Insert_ShouldSave_WhenCampaignHasNoEntryOfTheType(EntryActionType type)
    {
        GivenEntry(type == EntryActionType.ConfirmEmail ? EntryActionType.EmailInvite : EntryActionType.ConfirmEmail);

        _sut.Insert(Dto(type), Owner);

        _entryRepo.Verify(r => r.Insert(It.Is<CampaignEntry>(e => e.EntryType == (int)type)), Times.Once);
    }

    [Theory]
    [InlineData(EntryActionType.ConfirmEmail)]
    [InlineData(EntryActionType.EmailInvite)]
    public void Update_ShouldSave_WhenEditingTheOnlyEntryOfTheType(EntryActionType type)
    {
        GivenEntry(type);

        var saved = _sut.Update(Dto(type, ExistingEntryId, d => d.Entries = 7), Owner);

        Assert.Equal(7, saved.Entries);
    }

    [Theory]
    [InlineData(EntryActionType.ConfirmEmail, CampaignEntryService.DUPLICATE_CONFIRM_EMAIL_ENTRY)]
    [InlineData(EntryActionType.EmailInvite, CampaignEntryService.DUPLICATE_INVITE_ENTRY)]
    public void Update_ShouldRefuse_WhenChangingAnotherEntryToTheType(EntryActionType type, string message)
    {
        GivenEntry(type);
        _existing.Add(new CampaignEntry { EntryId = 46, CampaignId = CampaignId, EntryType = (int)EntryActionType.CreateYourOwn, Title = "Outra", Entries = 1 });

        var ex = Assert.Throws<DomainValidationException>(() => _sut.Update(Dto(type, 46), Owner));

        Assert.Contains(message, ex.Errors);
    }

    [Fact]
    public void Insert_ShouldKeepReferralLimit_ForEmailInvite_AndDropItForConfirmEmail()
    {
        var invite = _sut.Insert(Dto(EntryActionType.EmailInvite, change: d => d.ReferralLimit = 8), Owner);
        var confirm = _sut.Insert(Dto(EntryActionType.ConfirmEmail, change: d => d.ReferralLimit = 8), Owner);

        Assert.Equal(8, invite.ReferralLimit);
        Assert.Null(confirm.ReferralLimit);
    }

    [Fact]
    public void Insert_ShouldRefuseValidatorErrors_ForMandatoryOrDailyInvite()
    {
        var ex = Assert.Throws<DomainValidationException>(() =>
            _sut.Insert(Dto(EntryActionType.EmailInvite, change: d => { d.Mandatory = true; d.Daily = true; }), Owner));

        Assert.Contains(CampaignEntryValidator.INVITE_NOT_MANDATORY, ex.Errors);
        Assert.Contains(CampaignEntryValidator.DAILY_NOT_ALLOWED, ex.Errors);
    }
}
