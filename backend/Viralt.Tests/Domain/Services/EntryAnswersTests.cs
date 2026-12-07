using Microsoft.EntityFrameworkCore;
using Moq;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.DTO.Campaign;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.Repository;
using Viralt.Infra.Repository;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T036 (feature 008, US3) — <see cref="EntryAnswerService.GetAnswersAsync"/>: the owner sees the
/// answers of the bonus question (7), secret code (8) and crypto wallet (22); another owner (or a
/// missing campaign) gets null (404); types without answer and null values stay out; wrong secret
/// codes are never stored. Mocked repositories, plus an end-to-end case over an in-memory context.
/// </summary>
public class EntryAnswersTests
{
    private const long Owner = 1;
    private const long OtherOwner = 2;
    private const long CampaignId = 100;

    private readonly Mock<ICampaignRepository<Campaign>> _campaignRepo = new();
    private readonly Mock<IClientEntryRepository<ClientEntry>> _clientEntryRepo = new();
    private readonly EntryAnswerService _sut;

    public EntryAnswersTests()
    {
        _campaignRepo.Setup(r => r.GetById(CampaignId))
            .Returns(new Campaign { CampaignId = CampaignId, UserId = Owner, Title = "Campanha", Slug = "campanha" });
        _sut = new EntryAnswerService(_campaignRepo.Object, _clientEntryRepo.Object);
    }

    private static CampaignEntry Entry(long entryId, EntryActionType type, string title = "Tarefa", long campaignId = CampaignId) =>
        new() { EntryId = entryId, CampaignId = campaignId, EntryType = (int)type, Title = title };

    private static ClientEntry Completion(long clientId, CampaignEntry entry, string value, int minute) => new()
    {
        ClientId = clientId,
        EntryId = entry.EntryId,
        Entry = entry,
        EntryValue = value,
        CompletedAt = new DateTime(2026, 12, 6, 15, minute, 0)
    };

    private void GivenCompletions(params ClientEntry[] completions) =>
        _clientEntryRepo
            .Setup(r => r.ListAnswersByCampaignAsync(CampaignId, It.IsAny<IReadOnlyCollection<int>>()))
            .ReturnsAsync(completions);

    [Fact]
    public async Task GetAnswersAsync_ShouldReturnAnswersMapped_WhenUserOwnsCampaign()
    {
        var question = Entry(45, EntryActionType.BonusFormField, "Qual seu sabor favorito?");
        GivenCompletions(Completion(7, question, "Morango", 0));

        var answers = await _sut.GetAnswersAsync(CampaignId, Owner);

        var answer = Assert.Single(answers);
        Assert.Equal(7, answer.ClientId);
        Assert.Equal(45, answer.EntryId);
        Assert.Equal((int)EntryActionType.BonusFormField, answer.EntryType);
        Assert.Equal("Qual seu sabor favorito?", answer.EntryTitle);
        Assert.Equal("Morango", answer.Value);
        Assert.Equal(new DateTime(2026, 12, 6, 15, 0, 0), answer.CompletedAt);
    }

    [Fact]
    public async Task GetAnswersAsync_ShouldAskRepositoryForAnswerTypesOnly()
    {
        GivenCompletions();

        await _sut.GetAnswersAsync(CampaignId, Owner);

        _clientEntryRepo.Verify(r => r.ListAnswersByCampaignAsync(CampaignId,
            It.Is<IReadOnlyCollection<int>>(types => types.OrderBy(t => t).SequenceEqual(new[] { 7, 8, 22, 46 }))), Times.Once);
    }

    [Fact]
    public async Task GetAnswersAsync_ShouldReturnNull_WhenCampaignBelongsToAnotherOwner()
    {
        GivenCompletions(Completion(7, Entry(45, EntryActionType.BonusFormField), "Morango", 0));

        Assert.Null(await _sut.GetAnswersAsync(CampaignId, OtherOwner));
        _clientEntryRepo.Verify(r => r.ListAnswersByCampaignAsync(It.IsAny<long>(), It.IsAny<IReadOnlyCollection<int>>()), Times.Never);
    }

    [Fact]
    public async Task GetAnswersAsync_ShouldReturnNull_WhenCampaignDoesNotExist()
    {
        Assert.Null(await _sut.GetAnswersAsync(999, Owner));
    }

    [Fact]
    public async Task GetAnswersAsync_ShouldLeaveOutTypesWithoutAnswerAndEmptyValues()
    {
        var question = Entry(1, EntryActionType.BonusFormField);
        var code = Entry(2, EntryActionType.SecretCode);
        var wallet = Entry(3, EntryActionType.CryptoWallet);
        var link = Entry(4, EntryActionType.InstagramFollow);
        var custom = Entry(5, EntryActionType.CreateYourOwn);
        var calendar = Entry(6, EntryActionType.AddToCalendar);
        var otherCampaign = Entry(7, EntryActionType.BonusFormField, campaignId: 200);
        GivenCompletions(
            Completion(10, question, "Morango", 0),
            Completion(10, code, "VIRALT2026", 1),
            Completion(10, wallet, "0x52908400098527886E0F7030069857D2E4169EE7", 2),
            Completion(10, link, "valor", 3),
            Completion(10, custom, "valor", 4),
            Completion(10, calendar, "valor", 5),
            Completion(11, question, null, 6),
            Completion(11, code, "", 7),
            Completion(11, otherCampaign, "fora", 8),
            new ClientEntry { ClientId = 12, EntryId = null, Entry = null, EntryValue = "sem tarefa" });

        var answers = await _sut.GetAnswersAsync(CampaignId, Owner);

        Assert.Equal(new long[] { 1, 2, 3 }, answers.Select(a => a.EntryId));
        Assert.All(answers, a => Assert.Equal(10, a.ClientId));
    }

    [Fact]
    public async Task GetAnswersAsync_ShouldOrderByClientAndCompletedAt()
    {
        var question = Entry(1, EntryActionType.BonusFormField);
        var code = Entry(2, EntryActionType.SecretCode);
        GivenCompletions(
            Completion(20, code, "B2", 5),
            Completion(10, code, "A2", 9),
            Completion(20, question, "B1", 1),
            Completion(10, question, "A1", 3));

        var answers = await _sut.GetAnswersAsync(CampaignId, Owner);

        Assert.Equal(new[] { "A1", "A2", "B1", "B2" }, answers.Select(a => a.Value));
    }

    [Fact]
    public async Task GetAnswersAsync_ShouldKeepValueAsPlainText_WhenAnswerHasMarkup()
    {
        GivenCompletions(Completion(7, Entry(1, EntryActionType.BonusFormField), "<script>alert(1)</script>", 0));

        var answer = Assert.Single(await _sut.GetAnswersAsync(CampaignId, Owner));

        Assert.Equal("<script>alert(1)</script>", answer.Value);
    }

    // ---------- end to end over an in-memory context ----------

    [Fact]
    public async Task GetAnswersAsync_ShouldNotListWrongCodes_WhenParticipantMissedBeforeGettingItRight()
    {
        var options = new DbContextOptionsBuilder<ViraltContext>()
            .UseInMemoryDatabase($"entry-answers-{Guid.NewGuid():N}")
            .Options;
        using var context = new ViraltContext(options);

        var campaign = new Campaign { UserId = Owner, Title = "Campanha", Slug = "campanha", Status = 2, IsPublished = true, Timezone = "America/Sao_Paulo" };
        context.Campaigns.Add(campaign);
        context.SaveChanges();
        var ana = new Client { CampaignId = campaign.CampaignId, Token = "tok-ana", ReferralToken = "REFANA000000", Name = "Ana", Email = "ana@example.com", CreatedAt = new DateTime(2026, 11, 1) };
        var bruno = new Client { CampaignId = campaign.CampaignId, Token = "tok-bruno", ReferralToken = "REFBRUNO0000", Name = "Bruno", Email = "bruno@example.com", CreatedAt = new DateTime(2026, 11, 1) };
        context.Clients.AddRange(ana, bruno);
        var code = new CampaignEntry { CampaignId = campaign.CampaignId, EntryType = (int)EntryActionType.SecretCode, Title = "Código", Entries = 1, EntryValue = "VIRALT2026" };
        var question = new CampaignEntry { CampaignId = campaign.CampaignId, EntryType = (int)EntryActionType.BonusFormField, Title = "Sabor?", Entries = 1 };
        var link = new CampaignEntry { CampaignId = campaign.CampaignId, EntryType = (int)EntryActionType.InstagramFollow, Title = "Siga", Entries = 1, TargetUrl = "https://instagram.com/x" };
        context.CampaignEntries.AddRange(code, question, link);
        context.SaveChanges();

        var campaignRepository = new CampaignRepository(context);
        var clientEntryRepository = new ClientEntryRepository(context);
        var completion = new EntryCompletionService(new ClientRepository(context), new CampaignEntryRepository(context),
            campaignRepository, clientEntryRepository, new FixedTimeProvider(new DateTimeOffset(2026, 12, 6, 15, 0, 0, TimeSpan.Zero)));

        Assert.Equal(EntryCompletionCodes.WRONG_CODE, completion.Complete("tok-ana", code.EntryId, "ERRADO-1").Code);
        Assert.Equal(EntryCompletionCodes.WRONG_CODE, completion.Complete("tok-ana", code.EntryId, "ERRADO-2").Code);
        Assert.True(completion.Complete("tok-ana", code.EntryId, " viralt2026 ").Sucesso);
        Assert.True(completion.Complete("tok-ana", link.EntryId, "ignorado").Sucesso);
        Assert.True(completion.Complete("tok-bruno", question.EntryId, " Morango ").Sucesso);
        Assert.Equal(EntryCompletionCodes.WRONG_CODE, completion.Complete("tok-bruno", code.EntryId, "ERRADO-3").Code);

        var sut = new EntryAnswerService(campaignRepository, clientEntryRepository);
        var answers = await sut.GetAnswersAsync(campaign.CampaignId, Owner);

        Assert.Equal(2, answers.Count);
        Assert.Equal((ana.ClientId, code.EntryId, "viralt2026"), (answers[0].ClientId, answers[0].EntryId, answers[0].Value));
        Assert.Equal((bruno.ClientId, question.EntryId, "Morango"), (answers[1].ClientId, answers[1].EntryId, answers[1].Value));
        Assert.DoesNotContain(answers, a => a.Value.StartsWith("ERRADO"));
        Assert.Null(await sut.GetAnswersAsync(campaign.CampaignId, OtherOwner));
    }

    // ---------- T030 (feature 009): survey answers (type 46, answer_data) ----------

    [Fact]
    public async Task GetAnswersAsync_ShouldMapSurveySnapshotToAnswersWithNullValue()
    {
        var survey = Entry(60, EntryActionType.Survey, "Pesquisa rápida");
        var completion = Completion(7, survey, null, 0);
        completion.AnswerData = Viralt.Domain.Utils.EntryJson.SerializeAnswers(new List<EntrySurveyAnswerSnapshot>
        {
            new() { QuestionId = "q1", Question = "Qual produto você prefere?", Answer = new List<string> { "Camiseta" } },
            new() { QuestionId = "q2", Question = "Comentário", Answer = "<b>ótimo</b>" }
        });
        var question = Entry(45, EntryActionType.BonusFormField);
        GivenCompletions(completion, Completion(7, question, "Morango", 1));

        var answers = await _sut.GetAnswersAsync(CampaignId, Owner);

        Assert.Equal(2, answers.Count);
        var surveyAnswer = answers[0];
        Assert.Equal((int)EntryActionType.Survey, surveyAnswer.EntryType);
        Assert.Null(surveyAnswer.Value);
        Assert.Equal(new[] { "q1", "q2" }, surveyAnswer.Answers.Select(a => a.QuestionId));
        Assert.Equal("Qual produto você prefere?", surveyAnswer.Answers[0].Question);
        Assert.Equal("[\"Camiseta\"]", System.Text.Json.JsonSerializer.Serialize(surveyAnswer.Answers[0].Answer));
        Assert.Equal("<b>ótimo</b>", ((System.Text.Json.JsonElement)surveyAnswer.Answers[1].Answer).GetString()); // plain text
        // Non-survey answers keep "value" and have no "answers".
        Assert.Equal("Morango", answers[1].Value);
        Assert.Null(answers[1].Answers);
    }

    [Fact]
    public async Task GetAnswersAsync_ShouldLeaveOutSurveyCompletionWithoutAnswerData()
    {
        GivenCompletions(Completion(7, Entry(60, EntryActionType.Survey), null, 0));

        Assert.Empty(await _sut.GetAnswersAsync(CampaignId, Owner));
    }

    [Fact]
    public async Task GetAnswersAsync_ShouldReturnQuestionTextOfTheTime_WhenSurveyIsEditedAfterAnswering()
    {
        var options = new DbContextOptionsBuilder<ViraltContext>()
            .UseInMemoryDatabase($"entry-answers-survey-{Guid.NewGuid():N}")
            .Options;
        using var context = new ViraltContext(options);

        var campaign = new Campaign { UserId = Owner, Title = "Campanha", Slug = "campanha", Status = 2, IsPublished = true, Timezone = "America/Sao_Paulo" };
        context.Campaigns.Add(campaign);
        context.SaveChanges();
        var ana = new Client { CampaignId = campaign.CampaignId, Token = "tok-ana", ReferralToken = "REFANA000000", Name = "Ana", Email = "ana@example.com", CreatedAt = new DateTime(2026, 11, 1) };
        context.Clients.Add(ana);
        var definition = new EntrySurveyInfo
        {
            Questions = new List<EntrySurveyQuestionInfo>
            {
                new()
                {
                    Id = "q1", Text = "Qual produto você prefere?", Kind = EntrySurveyQuestionKinds.SINGLE, Required = true,
                    Options = new List<EntrySurveyOptionInfo> { new() { Id = "o1", Text = "Camiseta" }, new() { Id = "o2", Text = "Boné" } }
                },
                new() { Id = "q2", Text = "Por quê?", Kind = EntrySurveyQuestionKinds.TEXT }
            }
        };
        var survey = new CampaignEntry
        {
            CampaignId = campaign.CampaignId, EntryType = (int)EntryActionType.Survey, Title = "Pesquisa", Entries = 2,
            SurveyData = Viralt.Domain.Utils.EntryJson.SerializeSurvey(definition)
        };
        context.CampaignEntries.Add(survey);
        context.SaveChanges();

        var campaignRepository = new CampaignRepository(context);
        var clientEntryRepository = new ClientEntryRepository(context);
        var completion = new EntryCompletionService(new ClientRepository(context), new CampaignEntryRepository(context),
            campaignRepository, clientEntryRepository, new FixedTimeProvider(new DateTimeOffset(2026, 12, 6, 15, 0, 0, TimeSpan.Zero)));
        var result = completion.CompleteWithInput("tok-ana", survey.EntryId, new EntryCompletionInput
        {
            SurveyAnswers = new List<EntrySurveyAnswerInput>
            {
                new() { QuestionId = "q1", OptionIds = new List<string> { "o1" } },
                new() { QuestionId = "q2", Text = "Confortável" }
            }
        });
        Assert.True(result.Sucesso);

        // The organizer renames the question and the option afterwards.
        definition.Questions[0].Text = "Pergunta editada";
        definition.Questions[0].Options[0].Text = "Opção editada";
        survey.SurveyData = Viralt.Domain.Utils.EntryJson.SerializeSurvey(definition);
        context.SaveChanges();

        var answers = await new EntryAnswerService(campaignRepository, clientEntryRepository).GetAnswersAsync(campaign.CampaignId, Owner);

        var answer = Assert.Single(answers);
        Assert.Equal((int)EntryActionType.Survey, answer.EntryType);
        Assert.Null(answer.Value);
        Assert.Equal("Qual produto você prefere?", answer.Answers[0].Question);
        Assert.Equal("[\"Camiseta\"]", System.Text.Json.JsonSerializer.Serialize(answer.Answers[0].Answer));
        Assert.Equal("Por quê?", answer.Answers[1].Question);
        Assert.Equal("\"Confortável\"", System.Text.Json.JsonSerializer.Serialize(answer.Answers[1].Answer,
            new System.Text.Json.JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
    }
}
