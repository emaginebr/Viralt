using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.Domain.Utils;
using Viralt.DTO.Campaign;
using Viralt.Infra.Context;
using Viralt.Infra.Repository;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// Feature 009 — level 3 rules of <see cref="EntryCompletionService"/> (contracts/api.md §2, research
/// R2, R6, R8, R9, R10): refer a friend (T014), moderation rules shared with <c>submit-entry</c> (T022),
/// survey (T030), newsletter (T037) and loyalty bonus (T041). Real repositories over an in-memory
/// <see cref="ViraltContext"/>, as in <see cref="EntryCompletionServiceTests"/>.
/// </summary>
public class EntryCompletionLevel3Tests : IDisposable
{
    private const long Owner = 1;
    private const long OtherOwner = 2;
    private const string TokenA = "secret-token-a";
    private const string TokenB = "secret-token-b";
    private const string TokenNoEmail = "secret-token-no-email";
    private const string EmailA = "ana@example.com";
    private const string SaoPaulo = "America/Sao_Paulo";

    // 2026-12-01 14:00 UTC = 11:00 in São Paulo.
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 14, 0, 0, TimeSpan.Zero);

    private readonly ViraltContext _context;
    private readonly FixedTimeProvider _clock = new(Now);
    private readonly EntryCompletionService _sut;

    private readonly Campaign _campaign;
    private readonly Client _clientA;
    private readonly Client _clientB;
    private readonly Client _clientNoEmail;
    private int _referralSequence;

    public EntryCompletionLevel3Tests()
    {
        var options = new DbContextOptionsBuilder<ViraltContext>()
            .UseInMemoryDatabase($"entry-level3-{Guid.NewGuid():N}")
            .Options;
        _context = new ViraltContext(options);

        _campaign = NewCampaign(Owner, "campanha");
        _clientA = NewClient(_campaign, TokenA, EmailA);
        _clientB = NewClient(_campaign, TokenB, "bruno@example.com");
        _clientNoEmail = NewClient(_campaign, TokenNoEmail, null);

        _sut = new EntryCompletionService(
            new ClientRepository(_context),
            new CampaignEntryRepository(_context),
            new CampaignRepository(_context),
            new ClientEntryRepository(_context),
            _clock);
    }

    public void Dispose() => _context.Dispose();

    // ---------- helpers ----------

    private Campaign NewCampaign(long userId, string slug)
    {
        var campaign = new Campaign { UserId = userId, Title = slug, Slug = slug, Status = 2, IsPublished = true, Timezone = SaoPaulo };
        _context.Campaigns.Add(campaign);
        _context.SaveChanges();
        return campaign;
    }

    private Client NewClient(Campaign campaign, string token, string email)
    {
        var client = new Client
        {
            CampaignId = campaign.CampaignId,
            Token = token,
            ReferralToken = "REF" + Guid.NewGuid().ToString("N")[..9].ToUpperInvariant(),
            Name = email ?? "Sem e-mail",
            Email = email,
            CreatedAt = new DateTime(2026, 11, 1)
        };
        _context.Clients.Add(client);
        _context.SaveChanges();
        return client;
    }

    private CampaignEntry AddEntry(
        EntryActionType type,
        int entries = 3,
        bool mandatory = false,
        bool daily = false,
        int unlockAfterPoints = 0,
        string targetUrl = null,
        string entryLabel = null,
        int? referralLimit = null,
        int? minPreviousCampaigns = null,
        string surveyData = null)
    {
        var entry = new CampaignEntry
        {
            CampaignId = _campaign.CampaignId,
            EntryType = (int)type,
            Title = "Tarefa " + type,
            Entries = entries,
            Mandatory = mandatory,
            Daily = daily,
            UnlockAfterPoints = unlockAfterPoints,
            TargetUrl = targetUrl ?? (EntryActionTypes.IsLink((int)type) ? "https://exemplo.com" : null),
            EntryLabel = entryLabel,
            ReferralLimit = referralLimit,
            MinPreviousCampaigns = minPreviousCampaigns,
            SurveyData = surveyData
        };
        _context.CampaignEntries.Add(entry);
        _context.SaveChanges();
        return entry;
    }

    private ClientEntry AddRow(Client client, CampaignEntry entry, int status, DateTime? completedAt = null, int? earned = null)
    {
        var row = new ClientEntry
        {
            ClientId = client.ClientId,
            EntryId = entry.EntryId,
            Status = status,
            CompletedAt = completedAt ?? new DateTime(2026, 11, 30, 12, 0, 0),
            EntriesEarned = earned ?? (status == ClientEntryStatus.APPROVED ? entry.Entries : 0),
            FileKey = EntryActionTypes.IsModerated(entry.EntryType) ? $"submissions/{entry.CampaignId}/x.jpg" : null
        };
        _context.ClientEntries.Add(row);
        _context.SaveChanges();
        return row;
    }

    /// <summary>A friend registered with the referrer's link: the referral row, recorded with 0 points (R6).</summary>
    private Referral AddReferral(Client referrer)
    {
        var friend = NewClient(_campaign, $"friend-token-{++_referralSequence}", $"amigo{_referralSequence}@example.com");
        var referral = new Referral
        {
            CampaignId = referrer.CampaignId,
            ReferrerClientId = referrer.ClientId,
            ReferredClientId = friend.ClientId,
            CreatedAt = _clock.NowUnspecified,
            BonusEntriesAwarded = 0
        };
        _context.Referrals.Add(referral);
        _context.SaveChanges();
        return referral;
    }

    private int Credit(Client referrer) =>
        _sut.CreditReferral(referrer.ClientId, referrer.CampaignId, AddReferral(referrer).ReferralId);

    private void SetTotal(Client client, int total)
    {
        client.TotalEntries = total;
        _context.SaveChanges();
    }

    private int RowsOf(Client client) => _context.ClientEntries.Count(c => c.ClientId == client.ClientId);

    private static void AssertRefused(EntryCompletionResult result, string code)
    {
        Assert.False(result.Sucesso);
        Assert.Equal(code, result.Code);
        Assert.False(string.IsNullOrWhiteSpace(result.Mensagem));
        Assert.Null(result.EntriesEarned);
        Assert.Null(result.TotalEntries);
    }

    // =====================================================================
    // T014 — refer a friend (research R6)
    // =====================================================================

    [Fact]
    public void CreditReferral_ShouldCreditEntryPointsAndMarkReferral_WhenCampaignHasReferralEntry()
    {
        var entry = AddEntry(EntryActionType.ReferAFriend, entries: 3);
        var referral = AddReferral(_clientA);

        var points = _sut.CreditReferral(_clientA.ClientId, _campaign.CampaignId, referral.ReferralId);

        Assert.Equal(3, points);
        Assert.Equal(3, _clientA.TotalEntries);
        var row = Assert.Single(_context.ClientEntries.Where(c => c.ClientId == _clientA.ClientId));
        Assert.Equal(entry.EntryId, row.EntryId);
        Assert.Equal(ClientEntryStatus.APPROVED, row.Status);
        Assert.Equal(3, row.EntriesEarned);
        Assert.Equal(_clock.NowUnspecified, row.CompletedAt);
        _context.Entry(referral).Reload();
        Assert.Equal(entry.EntryId, referral.EntryId);
        Assert.Equal(3, referral.BonusEntriesAwarded);
    }

    [Fact]
    public void CreditReferral_ShouldCreditOneRowPerReferral_WhenThereIsNoLimit()
    {
        AddEntry(EntryActionType.ReferAFriend, entries: 2);

        var credits = Enumerable.Range(0, 4).Select(_ => Credit(_clientA)).ToList();

        Assert.Equal(new[] { 2, 2, 2, 2 }, credits);
        Assert.Equal(8, _clientA.TotalEntries);
        Assert.Equal(4, RowsOf(_clientA));
    }

    [Fact]
    public void CreditReferral_ShouldStopCrediting_WhenLimitIsReached()
    {
        var entry = AddEntry(EntryActionType.ReferAFriend, entries: 3, referralLimit: 2);

        var first = Credit(_clientA);
        var second = Credit(_clientA);
        var third = AddReferral(_clientA);
        var thirdPoints = _sut.CreditReferral(_clientA.ClientId, _campaign.CampaignId, third.ReferralId);

        Assert.Equal((3, 3, 0), (first, second, thirdPoints));
        Assert.Equal(6, _clientA.TotalEntries);
        Assert.Equal(2, _context.ClientEntries.Count(c => c.EntryId == entry.EntryId));
        // The third referral is still recorded, with no points and no entry.
        _context.Entry(third).Reload();
        Assert.Equal(0, third.BonusEntriesAwarded);
        Assert.Null(third.EntryId);
        Assert.Equal(3, _context.Referrals.Count(r => r.ReferrerClientId == _clientA.ClientId));
    }

    [Fact]
    public void CreditReferral_ShouldCountLimitPerReferrer_WhenAnotherParticipantReachedIt()
    {
        AddEntry(EntryActionType.ReferAFriend, entries: 3, referralLimit: 1);
        Credit(_clientA);

        Assert.Equal(3, Credit(_clientB));
        Assert.Equal(0, Credit(_clientA));
    }

    [Fact]
    public void CreditReferral_ShouldReturnZeroAndKeepReferral_WhenCampaignHasNoReferralEntry()
    {
        AddEntry(EntryActionType.VisitPage);
        var referral = AddReferral(_clientA);

        var points = _sut.CreditReferral(_clientA.ClientId, _campaign.CampaignId, referral.ReferralId);

        Assert.Equal(0, points);
        Assert.Equal(0, _clientA.TotalEntries);
        Assert.Equal(0, RowsOf(_clientA));
        var stored = Assert.Single(_context.Referrals);
        Assert.Equal(0, stored.BonusEntriesAwarded);
        Assert.Null(stored.EntryId);
    }

    [Fact]
    public void CreditReferral_ShouldNotCredit_WhenMandatoryEntryIsPendingForReferrer()
    {
        AddEntry(EntryActionType.VisitPage, mandatory: true);
        AddEntry(EntryActionType.ReferAFriend, entries: 3);

        Assert.Equal(0, Credit(_clientA));
        Assert.Equal(0, _clientA.TotalEntries);
        Assert.Equal(0, RowsOf(_clientA));
    }

    [Fact]
    public void CreditReferral_ShouldCredit_WhenMandatoryEntryWasCompleted()
    {
        var mandatory = AddEntry(EntryActionType.VisitPage, mandatory: true, entries: 1);
        AddEntry(EntryActionType.ReferAFriend, entries: 3);
        AddRow(_clientA, mandatory, ClientEntryStatus.APPROVED);
        SetTotal(_clientA, 1);

        Assert.Equal(3, Credit(_clientA));
        Assert.Equal(4, _clientA.TotalEntries);
    }

    [Fact]
    public void CreditReferral_ShouldNotCredit_WhenEntryIsLockedByPoints()
    {
        AddEntry(EntryActionType.ReferAFriend, entries: 3, unlockAfterPoints: 5);
        SetTotal(_clientA, 4);

        Assert.Equal(0, Credit(_clientA));
        Assert.Equal(4, _clientA.TotalEntries);
    }

    [Fact]
    public void CreditReferral_ShouldNotCreditRetroactively_WhenEntryIsUnlockedLater()
    {
        AddEntry(EntryActionType.ReferAFriend, entries: 3, unlockAfterPoints: 5);
        SetTotal(_clientA, 4);
        Assert.Equal(0, Credit(_clientA)); // locked: referral recorded without points

        SetTotal(_clientA, 5);
        Assert.Equal(3, Credit(_clientA)); // unlocked: only the new referral counts

        Assert.Equal(8, _clientA.TotalEntries);
        Assert.Equal(1, RowsOf(_clientA));
        Assert.Equal(new[] { 0, 3 }, _context.Referrals.OrderBy(r => r.ReferralId).Select(r => r.BonusEntriesAwarded));
    }

    [Theory]
    [InlineData(3)] // ended
    [InlineData(4)] // paused
    [InlineData(5)] // archived
    public void CreditReferral_ShouldNotCredit_WhenCampaignIsClosed(int status)
    {
        AddEntry(EntryActionType.ReferAFriend, entries: 3);
        _campaign.Status = status;
        _context.SaveChanges();

        Assert.Equal(0, Credit(_clientA));
        Assert.Equal(0, RowsOf(_clientA));
    }

    [Fact]
    public void CreditReferral_ShouldNotCredit_WhenCampaignEnded()
    {
        AddEntry(EntryActionType.ReferAFriend, entries: 3);
        _campaign.EndTime = _clock.NowUnspecified.AddMinutes(-1);
        _context.SaveChanges();

        Assert.Equal(0, Credit(_clientA));
    }

    [Fact]
    public void CreditReferral_ShouldNotCredit_WhenReferrerBelongsToAnotherCampaign()
    {
        AddEntry(EntryActionType.ReferAFriend, entries: 3);
        var other = NewCampaign(Owner, "outra");
        var stranger = NewClient(other, "stranger-token", "x@example.com");
        var referral = AddReferral(_clientA);

        Assert.Equal(0, _sut.CreditReferral(stranger.ClientId, _campaign.CampaignId, referral.ReferralId));
        Assert.Equal(0, _sut.CreditReferral(987654, _campaign.CampaignId, referral.ReferralId));
    }

    [Fact]
    public void CompleteEntry_ShouldReturnReferralAutomatic_WhenEntryIsReferAFriend()
    {
        var entry = AddEntry(EntryActionType.ReferAFriend, entries: 3);

        AssertRefused(_sut.Complete(TokenA, entry.EntryId, null), EntryCompletionCodes.REFERRAL_AUTOMATIC);
        Assert.Equal(0, RowsOf(_clientA));
    }

    [Fact]
    public void CompleteEntry_ShouldStillReturnReferralAutomatic_WhenReferrerAlreadyEarnedReferrals()
    {
        var entry = AddEntry(EntryActionType.ReferAFriend, entries: 3);
        Credit(_clientA);

        // Credited rows are not participant completions: never ALREADY_COMPLETED.
        AssertRefused(_sut.Complete(TokenA, entry.EntryId, null), EntryCompletionCodes.REFERRAL_AUTOMATIC);
        Assert.Equal(3, _clientA.TotalEntries);
    }

    [Fact]
    public void CompleteEntry_ShouldNotBeBlocked_ByLegacyMandatoryReferralEntry()
    {
        // Legacy data: a mandatory refer-a-friend entry (the validator now refuses it).
        AddEntry(EntryActionType.ReferAFriend, mandatory: true);
        var optional = AddEntry(EntryActionType.VisitPage, entries: 2);

        var result = _sut.Complete(TokenA, optional.EntryId, null);

        Assert.True(result.Sucesso);
        Assert.Equal(2, result.TotalEntries);
    }

    [Fact]
    public void CreditReferral_ShouldCredit_WhenLegacyReferralEntryIsMandatory()
    {
        AddEntry(EntryActionType.ReferAFriend, mandatory: true, entries: 3);

        Assert.Equal(3, Credit(_clientA));
    }

    // =====================================================================
    // T022 — moderation rules shared by complete-entry and submit-entry (research R2)
    // =====================================================================

    [Theory]
    [InlineData(EntryActionType.UploadFile)]
    [InlineData(EntryActionType.ManualPurchase)]
    public void CompleteEntry_ShouldReturnFileRequired_WhenTypeIsModerated(EntryActionType type)
    {
        var entry = AddEntry(type);

        AssertRefused(_sut.Complete(TokenA, entry.EntryId, "qualquer"), EntryCompletionCodes.FILE_REQUIRED);
        Assert.Equal(0, RowsOf(_clientA));
    }

    [Fact]
    public void CheckRules_ShouldReturnSubmissionPending_WhenSubmissionIsUnderReview()
    {
        var entry = AddEntry(EntryActionType.UploadFile);
        AddRow(_clientA, entry, ClientEntryStatus.PENDING);

        var check = _sut.CheckRules(TokenA, entry.EntryId);

        Assert.False(check.Passed);
        AssertRefused(check.Refusal, EntryCompletionCodes.SUBMISSION_PENDING);
    }

    [Fact]
    public void CheckRules_ShouldPass_WhenPreviousSubmissionWasRejected()
    {
        var entry = AddEntry(EntryActionType.UploadFile);
        AddRow(_clientA, entry, ClientEntryStatus.REJECTED);
        AddRow(_clientA, entry, ClientEntryStatus.REJECTED);

        Assert.True(_sut.CheckRules(TokenA, entry.EntryId).Passed);
    }

    [Fact]
    public void CheckRules_ShouldReturnAlreadyCompleted_WhenSubmissionWasApproved()
    {
        var entry = AddEntry(EntryActionType.ManualPurchase);
        AddRow(_clientA, entry, ClientEntryStatus.REJECTED);
        AddRow(_clientA, entry, ClientEntryStatus.APPROVED);

        AssertRefused(_sut.CheckRules(TokenA, entry.EntryId).Refusal, EntryCompletionCodes.ALREADY_COMPLETED);
    }

    [Fact]
    public void CompleteEntry_ShouldAllowOtherEntries_WhenMandatorySubmissionIsPending()
    {
        var mandatory = AddEntry(EntryActionType.UploadFile, mandatory: true);
        var optional = AddEntry(EntryActionType.VisitPage, entries: 2);
        AddRow(_clientA, mandatory, ClientEntryStatus.PENDING);

        Assert.True(_sut.Complete(TokenA, optional.EntryId, null).Sucesso);
    }

    [Fact]
    public void CompleteEntry_ShouldReturnMandatoryPending_WhenMandatorySubmissionWasRejected()
    {
        var mandatory = AddEntry(EntryActionType.UploadFile, mandatory: true);
        var optional = AddEntry(EntryActionType.VisitPage);
        AddRow(_clientA, mandatory, ClientEntryStatus.REJECTED);

        AssertRefused(_sut.Complete(TokenA, optional.EntryId, null), EntryCompletionCodes.MANDATORY_PENDING);
    }

    [Fact]
    public void CompleteEntry_ShouldIgnoreRejectedRow_WhenEvaluatingAlreadyCompleted()
    {
        // A rejected row of an honor-system entry (should not exist, but must not block either).
        var entry = AddEntry(EntryActionType.VisitPage, entries: 2);
        AddRow(_clientA, entry, ClientEntryStatus.REJECTED);

        Assert.True(_sut.Complete(TokenA, entry.EntryId, null).Sucesso);
    }

    // =====================================================================
    // T030 — survey (research R8)
    // =====================================================================

    private static EntrySurveyInfo Survey(bool multipleRequired = false) => new()
    {
        Questions = new List<EntrySurveyQuestionInfo>
        {
            new() { Id = "q1", Text = "Como nos conheceu?", Kind = EntrySurveyQuestionKinds.TEXT, Required = true },
            new()
            {
                Id = "q2", Text = "Qual produto você prefere?", Kind = EntrySurveyQuestionKinds.SINGLE, Required = true,
                Options = new List<EntrySurveyOptionInfo> { new() { Id = "o1", Text = "Camiseta" }, new() { Id = "o2", Text = "Boné" } }
            },
            new()
            {
                Id = "q3", Text = "Quais redes você usa?", Kind = EntrySurveyQuestionKinds.MULTIPLE, Required = multipleRequired,
                Options = new List<EntrySurveyOptionInfo>
                {
                    new() { Id = "a", Text = "Instagram" }, new() { Id = "b", Text = "TikTok" }, new() { Id = "c", Text = "YouTube" }
                }
            }
        }
    };

    private CampaignEntry AddSurvey(EntrySurveyInfo survey = null, int entries = 4) =>
        AddEntry(EntryActionType.Survey, entries: entries, surveyData: EntryJson.SerializeSurvey(survey ?? Survey()));

    private static EntrySurveyAnswerInput Text(string questionId, string text) => new() { QuestionId = questionId, Text = text };

    private static EntrySurveyAnswerInput Options(string questionId, params string[] optionIds) =>
        new() { QuestionId = questionId, OptionIds = optionIds.ToList() };

    private EntryCompletionResult Answer(CampaignEntry survey, params EntrySurveyAnswerInput[] answers) =>
        _sut.CompleteWithInput(TokenA, survey.EntryId, new EntryCompletionInput { SurveyAnswers = answers.ToList() });

    private static void AssertInvalidSurvey(EntryCompletionResult result, string expectedError)
    {
        AssertRefused(result, EntryCompletionCodes.INVALID_SURVEY);
        Assert.NotNull(result.Erros);
        Assert.Contains(expectedError, result.Erros);
    }

    [Fact]
    public void CompleteSurvey_ShouldCreditAndStoreSnapshot_WhenAnswersAreValid()
    {
        var survey = AddSurvey(entries: 4);

        var result = Answer(survey, Text("q1", "  Pelo Instagram  "), Options("q2", "o2"), Options("q3", "c", "a"));

        Assert.True(result.Sucesso);
        Assert.Equal(4, result.EntriesEarned);
        Assert.Equal(4, result.TotalEntries);
        var row = Assert.Single(_context.ClientEntries.Where(c => c.ClientId == _clientA.ClientId));
        Assert.Equal(ClientEntryStatus.APPROVED, row.Status);
        Assert.Null(row.EntryValue);

        var snapshot = EntryJson.ParseAnswers(row.AnswerData);
        Assert.Equal(new[] { "q1", "q2", "q3" }, snapshot.Select(s => s.QuestionId));
        Assert.Equal(new[] { "Como nos conheceu?", "Qual produto você prefere?", "Quais redes você usa?" }, snapshot.Select(s => s.Question));
        Assert.Equal("Pelo Instagram", ((JsonElement)snapshot[0].Answer).GetString());
        Assert.Equal(new[] { "Boné" }, ((JsonElement)snapshot[1].Answer).EnumerateArray().Select(e => e.GetString()));
        // Option texts of the time, in the survey order.
        Assert.Equal(new[] { "Instagram", "YouTube" }, ((JsonElement)snapshot[2].Answer).EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public void CompleteSurvey_ShouldKeepQuestionTextOfTheTime_WhenOrganizerEditsSurveyAfterwards()
    {
        var entry = AddSurvey();
        Assert.True(Answer(entry, Text("q1", "Amigos"), Options("q2", "o1")).Sucesso);

        var edited = Survey();
        edited.Questions[0].Text = "Pergunta nova";
        entry.SurveyData = EntryJson.SerializeSurvey(edited);
        _context.SaveChanges();

        var row = _context.ClientEntries.Single(c => c.ClientId == _clientA.ClientId);
        Assert.Equal("Como nos conheceu?", EntryJson.ParseAnswers(row.AnswerData)[0].Question);
    }

    [Fact]
    public void CompleteSurvey_ShouldSkipOptionalQuestion_WhenNotAnswered()
    {
        var survey = AddSurvey();

        var result = Answer(survey, Text("q1", "Amigos"), Options("q2", "o1"));

        Assert.True(result.Sucesso);
        var snapshot = EntryJson.ParseAnswers(_context.ClientEntries.Single(c => c.ClientId == _clientA.ClientId).AnswerData);
        Assert.Equal(new[] { "q1", "q2" }, snapshot.Select(s => s.QuestionId));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void CompleteSurvey_ShouldRefuse_WhenRequiredTextQuestionIsEmpty(string text)
    {
        var survey = AddSurvey();

        AssertInvalidSurvey(Answer(survey, Text("q1", text), Options("q2", "o1")), "q1: responda esta pergunta");
        Assert.Equal(0, RowsOf(_clientA));
        Assert.Equal(0, _clientA.TotalEntries);
    }

    [Fact]
    public void CompleteSurvey_ShouldRefuse_WhenRequiredQuestionIsMissing()
    {
        var survey = AddSurvey();

        AssertInvalidSurvey(Answer(survey, Text("q1", "Amigos")), "q2: responda esta pergunta");
    }

    [Fact]
    public void CompleteSurvey_ShouldRefuse_WhenRequiredMultipleHasNoOption()
    {
        var survey = AddSurvey(Survey(multipleRequired: true));

        AssertInvalidSurvey(Answer(survey, Text("q1", "Amigos"), Options("q2", "o1"), Options("q3")), "q3: responda esta pergunta");
    }

    [Fact]
    public void CompleteSurvey_ShouldRefuse_WhenOptionDoesNotExist()
    {
        var survey = AddSurvey();

        AssertInvalidSurvey(Answer(survey, Text("q1", "Amigos"), Options("q2", "o9")), "q2: opção inválida");
        Assert.Equal(0, RowsOf(_clientA));
    }

    [Fact]
    public void CompleteSurvey_ShouldRefuse_WhenOptionOfAnotherQuestionIsSent()
    {
        var survey = AddSurvey();

        AssertInvalidSurvey(Answer(survey, Text("q1", "Amigos"), Options("q2", "a")), "q2: opção inválida");
    }

    [Fact]
    public void CompleteSurvey_ShouldRefuse_WhenSingleChoiceHasTwoOptions()
    {
        var survey = AddSurvey();

        AssertInvalidSurvey(Answer(survey, Text("q1", "Amigos"), Options("q2", "o1", "o2")), "q2: escolha apenas uma opção");
    }

    [Fact]
    public void CompleteSurvey_ShouldRefuse_WhenQuestionIsUnknown()
    {
        var survey = AddSurvey();

        AssertInvalidSurvey(Answer(survey, Text("q1", "Amigos"), Options("q2", "o1"), Text("qx", "extra")), "qx: pergunta desconhecida");
    }

    [Fact]
    public void CompleteSurvey_ShouldRefuse_WhenQuestionIsAnsweredTwice()
    {
        var survey = AddSurvey();

        AssertInvalidSurvey(Answer(survey, Text("q1", "Amigos"), Text("q1", "Outro"), Options("q2", "o1")),
            "q1: pergunta respondida mais de uma vez");
    }

    [Fact]
    public void CompleteSurvey_ShouldRefuse_WhenTextHas301Characters()
    {
        var survey = AddSurvey();

        AssertInvalidSurvey(Answer(survey, Text("q1", new string('x', 301)), Options("q2", "o1")),
            "q1: a resposta deve ter no máximo 300 caracteres");
    }

    [Fact]
    public void CompleteSurvey_ShouldAccept_WhenTextHas300CharactersAfterTrim()
    {
        var survey = AddSurvey();

        Assert.True(Answer(survey, Text("q1", "  " + new string('x', 300) + "  "), Options("q2", "o1")).Sucesso);
    }

    [Fact]
    public void CompleteSurvey_ShouldReportOneErrorPerQuestion_WhenSeveralAreInvalid()
    {
        var survey = AddSurvey();

        var result = Answer(survey, Options("q2", "o1", "o2"), Options("q3", "zz"));

        AssertRefused(result, EntryCompletionCodes.INVALID_SURVEY);
        Assert.Equal(3, result.Erros.Count);
        Assert.All(result.Erros, e => Assert.Matches("^q[123]: ", e));
    }

    [Fact]
    public void CompleteSurvey_ShouldRefuse_WhenSurveyHasNoQuestions()
    {
        var survey = AddEntry(EntryActionType.Survey, surveyData: null);

        AssertRefused(Answer(survey, Text("q1", "x")), EntryCompletionCodes.INVALID_SURVEY);
    }

    [Fact]
    public void CompleteSurvey_ShouldReturnAlreadyCompleted_WhenAnsweredTwice()
    {
        var survey = AddSurvey();
        Assert.True(Answer(survey, Text("q1", "Amigos"), Options("q2", "o1")).Sucesso);

        AssertRefused(Answer(survey, Text("q1", "Amigos"), Options("q2", "o1")), EntryCompletionCodes.ALREADY_COMPLETED);
    }

    // =====================================================================
    // T037 — newsletter (research R9)
    // =====================================================================

    private const string Consent = "Quero receber novidades da Loja X por e-mail";

    private EntryCompletionResult Subscribe(string token, CampaignEntry entry, bool? consent) =>
        _sut.CompleteWithInput(token, entry.EntryId, new EntryCompletionInput { Consent = consent });

    [Theory]
    [InlineData(false)]
    [InlineData(null)]
    public void CompleteNewsletter_ShouldReturnConsentRequired_WhenConsentIsNotTrue(bool? consent)
    {
        var entry = AddEntry(EntryActionType.NewsletterSubscription, entryLabel: Consent);

        AssertRefused(Subscribe(TokenA, entry, consent), EntryCompletionCodes.CONSENT_REQUIRED);
        Assert.Equal(0, RowsOf(_clientA));
        Assert.Equal(0, _clientA.TotalEntries);
    }

    [Fact]
    public void CompleteNewsletter_ShouldReturnEmailRequired_WhenParticipantHasNoEmail()
    {
        var entry = AddEntry(EntryActionType.NewsletterSubscription, entryLabel: Consent);

        AssertRefused(Subscribe(TokenNoEmail, entry, true), EntryCompletionCodes.EMAIL_REQUIRED);
        Assert.Equal(0, RowsOf(_clientNoEmail));
    }

    [Fact]
    public void CompleteNewsletter_ShouldCreditAndStoreCurrentConsentText_WhenConsentIsTrue()
    {
        var entry = AddEntry(EntryActionType.NewsletterSubscription, entries: 2, entryLabel: "Texto antigo");
        entry.EntryLabel = Consent; // organizer edits the text before the participant consents
        _context.SaveChanges();

        var result = _sut.CompleteWithInput(TokenA, entry.EntryId, new EntryCompletionInput { Consent = true, EntryValue = "ignorado" });

        Assert.True(result.Sucesso);
        Assert.Equal(2, result.TotalEntries);
        var row = _context.ClientEntries.Single(c => c.ClientId == _clientA.ClientId);
        Assert.Equal(Consent, row.EntryValue);
        Assert.Equal(ClientEntryStatus.APPROVED, row.Status);
        Assert.Equal(_clock.NowUnspecified, row.CompletedAt);
    }

    [Fact]
    public void CompleteNewsletter_ShouldBeOnceOnly_EvenWhenLegacyEntryIsDaily()
    {
        var entry = AddEntry(EntryActionType.NewsletterSubscription, daily: true, entryLabel: Consent);
        AddRow(_clientA, entry, ClientEntryStatus.APPROVED, completedAt: _clock.NowUnspecified.AddDays(-3));

        AssertRefused(Subscribe(TokenA, entry, true), EntryCompletionCodes.ALREADY_COMPLETED);
    }

    // =====================================================================
    // T041 — loyalty bonus (research R10)
    // =====================================================================

    private Campaign PreviousCampaignWith(long ownerUserId, params string[] emails)
    {
        var campaign = NewCampaign(ownerUserId, "anterior-" + Guid.NewGuid().ToString("N")[..8]);
        campaign.Status = 3; // ended
        _context.SaveChanges();
        foreach (var email in emails)
            NewClient(campaign, Guid.NewGuid().ToString("N"), email);
        return campaign;
    }

    private EntryCompletionResult Redeem(string token, CampaignEntry entry) => _sut.Complete(token, entry.EntryId, null);

    private static void AssertNotEligible(EntryCompletionResult result)
    {
        AssertRefused(result, EntryCompletionCodes.LOYALTY_NOT_ELIGIBLE);
        Assert.Equal(EntryCompletionService.MSG_LOYALTY_NOT_ELIGIBLE, result.Mensagem);
        Assert.DoesNotMatch(@"\d", result.Mensagem);
    }

    [Fact]
    public void CompleteLoyalty_ShouldCredit_WhenEmailIsInPreviousCampaignOfSameOwner()
    {
        PreviousCampaignWith(Owner, EmailA);
        var entry = AddEntry(EntryActionType.LoyaltyBonus, entries: 5, minPreviousCampaigns: 1);

        var result = Redeem(TokenA, entry);

        Assert.True(result.Sucesso);
        Assert.Equal(5, result.TotalEntries);
        Assert.Equal(5, _clientA.TotalEntries);
    }

    [Fact]
    public void CompleteLoyalty_ShouldUseOneAsMinimum_WhenMinPreviousCampaignsIsNull()
    {
        PreviousCampaignWith(Owner, EmailA);
        var entry = AddEntry(EntryActionType.LoyaltyBonus, minPreviousCampaigns: null);

        Assert.True(Redeem(TokenA, entry).Sucesso);
        AssertNotEligible(Redeem(TokenB, entry));
    }

    [Fact]
    public void CompleteLoyalty_ShouldRefuse_WhenParticipantIsNew()
    {
        var entry = AddEntry(EntryActionType.LoyaltyBonus, minPreviousCampaigns: 1);

        AssertNotEligible(Redeem(TokenB, entry));
        Assert.Equal(0, RowsOf(_clientB));
    }

    [Fact]
    public void CompleteLoyalty_ShouldRefuse_WhenEmailIsOnlyInCampaignsOfAnotherOwner()
    {
        PreviousCampaignWith(OtherOwner, EmailA);
        PreviousCampaignWith(OtherOwner, EmailA);
        var entry = AddEntry(EntryActionType.LoyaltyBonus, minPreviousCampaigns: 1);

        AssertNotEligible(Redeem(TokenA, entry));
    }

    [Fact]
    public void CompleteLoyalty_ShouldRefuse_WhenMinimumIsTwoAndParticipantJoinedOneCampaign()
    {
        // Two registrations in the same previous campaign still count as one campaign.
        PreviousCampaignWith(Owner, EmailA, " ANA@example.com");
        PreviousCampaignWith(OtherOwner, EmailA);
        var entry = AddEntry(EntryActionType.LoyaltyBonus, minPreviousCampaigns: 2);

        AssertNotEligible(Redeem(TokenA, entry));
    }

    [Fact]
    public void CompleteLoyalty_ShouldCredit_WhenMinimumIsTwoAndParticipantJoinedTwoCampaigns()
    {
        PreviousCampaignWith(Owner, EmailA);
        PreviousCampaignWith(Owner, EmailA);
        var entry = AddEntry(EntryActionType.LoyaltyBonus, minPreviousCampaigns: 2);

        Assert.True(Redeem(TokenA, entry).Sucesso);
    }

    [Theory]
    [InlineData("ANA@EXAMPLE.COM")]
    [InlineData("  Ana@Example.com  ")]
    [InlineData("ana@example.com ")]
    public void CompleteLoyalty_ShouldCredit_WhenPreviousEmailDiffersInCaseOrSpaces(string previousEmail)
    {
        PreviousCampaignWith(Owner, previousEmail);
        var entry = AddEntry(EntryActionType.LoyaltyBonus, minPreviousCampaigns: 1);

        Assert.True(Redeem(TokenA, entry).Sucesso);
    }

    [Fact]
    public void CompleteLoyalty_ShouldReturnEmailRequired_WhenParticipantHasNoEmail()
    {
        PreviousCampaignWith(Owner, EmailA);
        var entry = AddEntry(EntryActionType.LoyaltyBonus, minPreviousCampaigns: 1);

        AssertRefused(Redeem(TokenNoEmail, entry), EntryCompletionCodes.EMAIL_REQUIRED);
    }

    [Fact]
    public void CompleteLoyalty_ShouldNotCountCurrentCampaign()
    {
        // Another participant of the very same campaign with A's e-mail (legacy duplicate) is not "previous".
        NewClient(_campaign, "dup-token", " Ana@Example.com ");
        var entry = AddEntry(EntryActionType.LoyaltyBonus, minPreviousCampaigns: 1);

        AssertNotEligible(Redeem(TokenA, entry));
    }

    [Fact]
    public void CompleteLoyalty_ShouldBeOnceOnly()
    {
        PreviousCampaignWith(Owner, EmailA);
        var entry = AddEntry(EntryActionType.LoyaltyBonus, minPreviousCampaigns: 1);
        Assert.True(Redeem(TokenA, entry).Sucesso);

        AssertRefused(Redeem(TokenA, entry), EntryCompletionCodes.ALREADY_COMPLETED);
    }
}
