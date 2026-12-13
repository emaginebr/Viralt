using Moq;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.Domain.Utils;
using Viralt.Domain.Validators;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.Repository;

using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T014/T030/T041 (feature 009) — rules of <see cref="CampaignEntryService"/> for the level 3 entries:
/// a single refer-a-friend entry per campaign (<c>DUPLICATE_REFERRAL_ENTRY</c>), refer-a-friend never
/// daily nor mandatory, the level 3 fields kept only for their own type, <c>minPreviousCampaigns</c>
/// defaulting to 1, and the survey stored as JSON and read back. Mocked repositories.
/// </summary>
public class CampaignEntryServiceLevel3Tests
{
    private const long Owner = 1;
    private const long CampaignId = 100;
    private const long ReferralEntryId = 45;

    private readonly Mock<ICampaignEntryRepository<CampaignEntry>> _entryRepo = new();
    private readonly Mock<ICampaignRepository<Campaign>> _campaignRepo = new();
    private readonly List<CampaignEntry> _existing = new();
    private readonly CampaignEntryService _sut;

    public CampaignEntryServiceLevel3Tests()
    {
        _campaignRepo.Setup(r => r.GetById(CampaignId))
            .Returns(new Campaign { CampaignId = CampaignId, UserId = Owner, Title = "Campanha", Slug = "campanha" });
        _entryRepo.Setup(r => r.Insert(It.IsAny<CampaignEntry>())).Returns<CampaignEntry>(e => e);
        _entryRepo.Setup(r => r.Update(It.IsAny<CampaignEntry>())).Returns<CampaignEntry>(e => e);
        _entryRepo.Setup(r => r.ListEntries(CampaignId)).Returns(() => _existing);
        _entryRepo.Setup(r => r.GetById(It.IsAny<long>())).Returns<long>(id => _existing.FirstOrDefault(e => e.EntryId == id));
        _sut = new CampaignEntryService(_entryRepo.Object, _campaignRepo.Object, new CampaignEntryValidator(), TestPlans.Unlimited());
    }

    private void GivenReferralEntry() =>
        _existing.Add(new CampaignEntry { EntryId = ReferralEntryId, CampaignId = CampaignId, EntryType = (int)EntryActionType.ReferAFriend, Title = "Indique", Entries = 3 });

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

    // ---------- refer a friend ----------

    [Fact]
    public void Insert_ShouldSave_WhenCampaignHasNoReferralEntry()
    {
        var saved = _sut.Insert(Dto(EntryActionType.ReferAFriend, change: d => d.ReferralLimit = 5), Owner);

        Assert.Equal(5, saved.ReferralLimit);
        _entryRepo.Verify(r => r.Insert(It.Is<CampaignEntry>(e => e.ReferralLimit == 5)), Times.Once);
    }

    [Fact]
    public void Insert_ShouldThrowDuplicateReferral_WhenCampaignAlreadyHasReferralEntry()
    {
        GivenReferralEntry();

        var ex = Assert.Throws<DomainValidationException>(() => _sut.Insert(Dto(EntryActionType.ReferAFriend), Owner));

        Assert.Equal(CampaignEntryService.INVALID_ENTRY, ex.Message);
        Assert.Equal(new[] { CampaignEntryService.DUPLICATE_REFERRAL_ENTRY }, ex.Errors);
        _entryRepo.Verify(r => r.Insert(It.IsAny<CampaignEntry>()), Times.Never);
    }

    [Fact]
    public void Insert_ShouldThrowDuplicateReferral_EvenWhenDtoCarriesTheExistingEntryId()
    {
        // Insert ignores the id sent by the client, so it cannot pass as "the same entry".
        GivenReferralEntry();

        var ex = Assert.Throws<DomainValidationException>(() => _sut.Insert(Dto(EntryActionType.ReferAFriend, ReferralEntryId), Owner));

        Assert.Contains(CampaignEntryService.DUPLICATE_REFERRAL_ENTRY, ex.Errors);
    }

    [Fact]
    public void Update_ShouldSave_WhenEditingTheOnlyReferralEntry()
    {
        GivenReferralEntry();

        var saved = _sut.Update(Dto(EntryActionType.ReferAFriend, ReferralEntryId, d => d.Entries = 4), Owner);

        Assert.Equal(4, saved.Entries);
    }

    [Fact]
    public void Update_ShouldThrowDuplicateReferral_WhenChangingAnotherEntryToReferAFriend()
    {
        GivenReferralEntry();
        _existing.Add(new CampaignEntry { EntryId = 46, CampaignId = CampaignId, EntryType = (int)EntryActionType.CreateYourOwn, Title = "Outra", Entries = 1 });

        var ex = Assert.Throws<DomainValidationException>(() => _sut.Update(Dto(EntryActionType.ReferAFriend, 46), Owner));

        Assert.Contains(CampaignEntryService.DUPLICATE_REFERRAL_ENTRY, ex.Errors);
        _entryRepo.Verify(r => r.Update(It.IsAny<CampaignEntry>()), Times.Never);
    }

    [Fact]
    public void Insert_ShouldThrowValidation_WhenReferralEntryIsDaily()
    {
        var ex = Assert.Throws<DomainValidationException>(() => _sut.Insert(Dto(EntryActionType.ReferAFriend, change: d => d.Daily = true), Owner));

        Assert.Equal(new[] { CampaignEntryValidator.DAILY_NOT_ALLOWED }, ex.Errors);
    }

    [Fact]
    public void Insert_ShouldThrowValidation_WhenReferralEntryIsMandatory()
    {
        var ex = Assert.Throws<DomainValidationException>(() => _sut.Insert(Dto(EntryActionType.ReferAFriend, change: d => d.Mandatory = true), Owner));

        Assert.Equal(new[] { CampaignEntryValidator.REFERRAL_NOT_MANDATORY }, ex.Errors);
    }

    [Fact]
    public void Insert_ShouldReportDuplicateAndDailyTogether()
    {
        GivenReferralEntry();

        var ex = Assert.Throws<DomainValidationException>(() => _sut.Insert(Dto(EntryActionType.ReferAFriend, change: d => d.Daily = true), Owner));

        Assert.Contains(CampaignEntryValidator.DAILY_NOT_ALLOWED, ex.Errors);
        Assert.Contains(CampaignEntryService.DUPLICATE_REFERRAL_ENTRY, ex.Errors);
    }

    // ---------- level 3 fields normalization ----------

    [Fact]
    public void Insert_ShouldDefaultMinPreviousCampaignsToOne_WhenLoyaltyBonusHasNone()
    {
        var saved = _sut.Insert(Dto(EntryActionType.LoyaltyBonus), Owner);

        Assert.Equal(1, saved.MinPreviousCampaigns);
    }

    [Fact]
    public void Insert_ShouldClearLevel3FieldsOfOtherTypes()
    {
        var saved = _sut.Insert(Dto(EntryActionType.CreateYourOwn, change: d =>
        {
            d.Instructions = "Faça algo";
            d.ReferralLimit = 3;
            d.MinPreviousCampaigns = 2;
            d.Survey = new EntrySurveyInfo { Questions = new() { new() { Id = "q1", Text = "?", Kind = "text" } } };
        }), Owner);

        Assert.Null(saved.ReferralLimit);
        Assert.Null(saved.MinPreviousCampaigns);
        Assert.Null(saved.Survey);
        _entryRepo.Verify(r => r.Insert(It.Is<CampaignEntry>(e => e.SurveyData == null && e.ReferralLimit == null && e.MinPreviousCampaigns == null)));
    }

    [Fact]
    public void Insert_ShouldThrowValidation_WhenLoyaltyMinimumIsOutOfRange()
    {
        var ex = Assert.Throws<DomainValidationException>(() =>
            _sut.Insert(Dto(EntryActionType.LoyaltyBonus, change: d => d.MinPreviousCampaigns = 11), Owner));

        Assert.Equal(new[] { CampaignEntryValidator.MIN_PREVIOUS_CAMPAIGNS_RANGE }, ex.Errors);
    }

    [Fact]
    public void Insert_ShouldTrimAndLowerCaseSurveyAndStoreItAsJson()
    {
        CampaignEntry stored = null;
        _entryRepo.Setup(r => r.Insert(It.IsAny<CampaignEntry>())).Callback<CampaignEntry>(e => stored = e).Returns<CampaignEntry>(e => e);

        var saved = _sut.Insert(Dto(EntryActionType.Survey, change: d => d.Survey = new EntrySurveyInfo
        {
            Questions = new()
            {
                new()
                {
                    Id = " q1 ", Text = "  Qual produto?  ", Kind = " SINGLE ", Required = true,
                    Options = new() { new() { Id = " o1", Text = " Camiseta " }, new() { Id = "o2 ", Text = "Boné" } }
                },
                new() { Id = "q2", Text = "Comentário", Kind = "Text", Options = null }
            }
        }), Owner);

        var survey = EntryJson.ParseSurvey(stored.SurveyData);
        Assert.Equal(new[] { "q1", "q2" }, survey.Questions.Select(q => q.Id));
        Assert.Equal("Qual produto?", survey.Questions[0].Text);
        Assert.Equal(EntrySurveyQuestionKinds.SINGLE, survey.Questions[0].Kind);
        Assert.Equal(new[] { "o1", "o2" }, survey.Questions[0].Options.Select(o => o.Id));
        Assert.Equal("Camiseta", survey.Questions[0].Options[0].Text);
        Assert.Equal(EntrySurveyQuestionKinds.TEXT, survey.Questions[1].Kind);
        Assert.Empty(survey.Questions[1].Options);
        Assert.Contains("\"questions\"", stored.SurveyData);
        // Read back as the REST DTO.
        Assert.Equal(2, saved.Survey.Questions.Count);
    }

    [Fact]
    public void Insert_ShouldThrowValidation_WhenSurveyHasNoQuestions()
    {
        var ex = Assert.Throws<DomainValidationException>(() =>
            _sut.Insert(Dto(EntryActionType.Survey, change: d => d.Survey = new EntrySurveyInfo()), Owner));

        Assert.Equal(new[] { CampaignEntryValidator.SURVEY_QUESTIONS_COUNT }, ex.Errors);
    }

    [Fact]
    public void ListByCampaign_ShouldReturnLevel3Fields()
    {
        var survey = new EntrySurveyInfo { Questions = new() { new() { Id = "q1", Text = "Por quê?", Kind = "text", Required = true } } };
        _existing.Add(new CampaignEntry { EntryId = 1, CampaignId = CampaignId, EntryType = (int)EntryActionType.ReferAFriend, Title = "Indique", ReferralLimit = 2 });
        _existing.Add(new CampaignEntry { EntryId = 2, CampaignId = CampaignId, EntryType = (int)EntryActionType.LoyaltyBonus, Title = "Fiel", MinPreviousCampaigns = 3 });
        _existing.Add(new CampaignEntry { EntryId = 3, CampaignId = CampaignId, EntryType = (int)EntryActionType.Survey, Title = "Pesquisa", SurveyData = EntryJson.SerializeSurvey(survey) });

        var list = _sut.ListByCampaign(CampaignId, Owner);

        Assert.Equal(2, list[0].ReferralLimit);
        Assert.Equal(3, list[1].MinPreviousCampaigns);
        Assert.Equal("Por quê?", Assert.Single(list[2].Survey.Questions).Text);
    }
}
