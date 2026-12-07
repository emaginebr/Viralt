using Viralt.Domain.Validators;
using Viralt.DTO.Campaign;

namespace Viralt.Tests.Domain.Validators;

/// <summary>
/// T014/T022/T030/T037/T041 (feature 009, contracts/api.md §1) — level 3 rules of
/// <see cref="CampaignEntryValidator"/>: refer a friend (3), newsletter (4), upload file (5), manual
/// purchase (16), survey (46) and loyalty bonus (47).
/// </summary>
public class CampaignEntryValidatorLevel3Tests
{
    private readonly CampaignEntryValidator _sut = new();

    private static CampaignEntryDefinitionInfo OfType(EntryActionType type, Action<CampaignEntryDefinitionInfo> change = null)
    {
        var dto = new CampaignEntryDefinitionInfo
        {
            CampaignId = 12,
            EntryType = (int)type,
            Title = "Tarefa",
            Entries = 2,
            UnlockAfterPoints = 0
        };
        switch (type)
        {
            case EntryActionType.NewsletterSubscription:
                dto.EntryLabel = "Quero receber novidades por e-mail";
                break;
            case EntryActionType.UploadFile:
                dto.Instructions = "Envie uma foto com o produto";
                break;
            case EntryActionType.Survey:
                dto.Survey = ValidSurvey();
                break;
        }
        change?.Invoke(dto);
        return dto;
    }

    private List<string> Errors(CampaignEntryDefinitionInfo dto) =>
        _sut.Validate(dto).Errors.Select(e => e.ErrorMessage).ToList();

    private void AssertValid(CampaignEntryDefinitionInfo dto) => Assert.Empty(Errors(dto));

    public static IEnumerable<object[]> Level3Types() => new[]
    {
        new object[] { EntryActionType.ReferAFriend },
        new object[] { EntryActionType.NewsletterSubscription },
        new object[] { EntryActionType.UploadFile },
        new object[] { EntryActionType.ManualPurchase },
        new object[] { EntryActionType.Survey },
        new object[] { EntryActionType.LoyaltyBonus }
    };

    [Theory]
    [MemberData(nameof(Level3Types))]
    public void Validate_ShouldPass_WhenLevel3EntryIsComplete(EntryActionType type)
    {
        Assert.True(EntryActionTypes.IsEnabled((int)type));
        AssertValid(OfType(type));
    }

    // ---------- once-only types: 3, 4, 47 ----------

    [Theory]
    [InlineData(EntryActionType.ReferAFriend)]
    [InlineData(EntryActionType.NewsletterSubscription)]
    [InlineData(EntryActionType.LoyaltyBonus)]
    public void Validate_ShouldFail_WhenOnceOnlyTypeIsDaily(EntryActionType type)
    {
        Assert.Equal(new[] { CampaignEntryValidator.DAILY_NOT_ALLOWED }, Errors(OfType(type, d => d.Daily = true)));
    }

    [Theory]
    [InlineData(EntryActionType.UploadFile)]
    [InlineData(EntryActionType.ManualPurchase)]
    [InlineData(EntryActionType.Survey)]
    public void Validate_ShouldAllowDaily_WhenTypeIsNotOnceOnly(EntryActionType type)
    {
        AssertValid(OfType(type, d => d.Daily = true));
    }

    // ---------- 3 refer a friend ----------

    [Theory]
    [InlineData(null)]
    [InlineData(1)]
    [InlineData(1000)]
    public void Validate_ShouldPass_WhenReferralLimitIsNullOrInRange(int? limit)
    {
        AssertValid(OfType(EntryActionType.ReferAFriend, d => d.ReferralLimit = limit));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1001)]
    public void Validate_ShouldFail_WhenReferralLimitIsOutOfRange(int limit)
    {
        Assert.Equal(new[] { CampaignEntryValidator.REFERRAL_LIMIT_RANGE },
            Errors(OfType(EntryActionType.ReferAFriend, d => d.ReferralLimit = limit)));
    }

    [Fact]
    public void Validate_ShouldFail_WhenReferralEntryIsMandatory()
    {
        Assert.Equal(new[] { CampaignEntryValidator.REFERRAL_NOT_MANDATORY },
            Errors(OfType(EntryActionType.ReferAFriend, d => d.Mandatory = true)));
    }

    [Fact]
    public void Validate_ShouldNotRequireTargetUrl_WhenTypeIsReferAFriend()
    {
        AssertValid(OfType(EntryActionType.ReferAFriend, d => d.TargetUrl = null));
    }

    // ---------- 4 newsletter ----------

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_ShouldFail_WhenNewsletterHasNoConsentText(string label)
    {
        var errors = Errors(OfType(EntryActionType.NewsletterSubscription, d => d.EntryLabel = label));

        Assert.Equal(new[] { CampaignEntryValidator.CONSENT_REQUIRED }, errors);
    }

    [Fact]
    public void Validate_ShouldPass_WhenConsentTextHas300Characters()
    {
        AssertValid(OfType(EntryActionType.NewsletterSubscription, d => d.EntryLabel = new string('c', 300)));
    }

    [Fact]
    public void Validate_ShouldFail_WhenConsentTextHas301Characters()
    {
        Assert.Equal(new[] { CampaignEntryValidator.CONSENT_TOO_LONG },
            Errors(OfType(EntryActionType.NewsletterSubscription, d => d.EntryLabel = new string('c', 301))));
    }

    // ---------- 5 upload file / 16 manual purchase ----------

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void Validate_ShouldFail_WhenUploadFileHasNoInstructions(string instructions)
    {
        Assert.Equal(new[] { CampaignEntryValidator.UPLOAD_INSTRUCTIONS_REQUIRED },
            Errors(OfType(EntryActionType.UploadFile, d => d.Instructions = instructions)));
    }

    [Fact]
    public void Validate_ShouldFail_WhenUploadInstructionsHave501Characters()
    {
        Assert.Equal(new[] { CampaignEntryValidator.INSTRUCTIONS_TOO_LONG },
            Errors(OfType(EntryActionType.UploadFile, d => d.Instructions = new string('i', 501))));
    }

    [Fact]
    public void Validate_ShouldPass_WhenManualPurchaseHasOptionalFieldsAtLimit()
    {
        AssertValid(OfType(EntryActionType.ManualPurchase, d =>
        {
            d.Instructions = new string('i', 500);
            d.EntryLabel = new string('l', 300);
        }));
    }

    [Fact]
    public void Validate_ShouldFail_WhenManualPurchaseFieldsAreTooLong()
    {
        var errors = Errors(OfType(EntryActionType.ManualPurchase, d =>
        {
            d.Instructions = new string('i', 501);
            d.EntryLabel = new string('l', 301);
        }));

        Assert.Contains(CampaignEntryValidator.INSTRUCTIONS_TOO_LONG, errors);
        Assert.Contains(CampaignEntryValidator.ORDER_LABEL_TOO_LONG, errors);
    }

    // ---------- 47 loyalty bonus ----------

    [Theory]
    [InlineData(null)]
    [InlineData(1)]
    [InlineData(10)]
    public void Validate_ShouldPass_WhenMinPreviousCampaignsIsNullOrInRange(int? minimum)
    {
        AssertValid(OfType(EntryActionType.LoyaltyBonus, d => d.MinPreviousCampaigns = minimum));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    [InlineData(-3)]
    public void Validate_ShouldFail_WhenMinPreviousCampaignsIsOutOfRange(int minimum)
    {
        Assert.Equal(new[] { CampaignEntryValidator.MIN_PREVIOUS_CAMPAIGNS_RANGE },
            Errors(OfType(EntryActionType.LoyaltyBonus, d => d.MinPreviousCampaigns = minimum)));
    }

    // ---------- 46 survey ----------

    private static EntrySurveyQuestionInfo TextQuestion(string id, string text = "Como nos conheceu?") =>
        new() { Id = id, Text = text, Kind = EntrySurveyQuestionKinds.TEXT, Required = true };

    private static EntrySurveyQuestionInfo ChoiceQuestion(string id, string kind = EntrySurveyQuestionKinds.SINGLE, int options = 2) => new()
    {
        Id = id,
        Text = "Qual você prefere?",
        Kind = kind,
        Options = Enumerable.Range(1, options).Select(i => new EntrySurveyOptionInfo { Id = $"o{i}", Text = $"Opção {i}" }).ToList()
    };

    private static EntrySurveyInfo ValidSurvey() => new()
    {
        Questions = new List<EntrySurveyQuestionInfo>
        {
            TextQuestion("q1"),
            ChoiceQuestion("q2"),
            ChoiceQuestion("q3", EntrySurveyQuestionKinds.MULTIPLE, 10)
        }
    };

    private List<string> SurveyErrors(params EntrySurveyQuestionInfo[] questions) =>
        Errors(OfType(EntryActionType.Survey, d => d.Survey = new EntrySurveyInfo { Questions = questions.ToList() }));

    [Fact]
    public void Validate_ShouldFail_WhenSurveyIsMissing()
    {
        Assert.Equal(new[] { CampaignEntryValidator.SURVEY_QUESTIONS_COUNT }, Errors(OfType(EntryActionType.Survey, d => d.Survey = null)));
    }

    [Fact]
    public void Validate_ShouldFail_WhenSurveyHasNoQuestions()
    {
        Assert.Equal(new[] { CampaignEntryValidator.SURVEY_QUESTIONS_COUNT }, SurveyErrors());
    }

    [Fact]
    public void Validate_ShouldFail_WhenSurveyHas11Questions()
    {
        var questions = Enumerable.Range(1, 11).Select(i => TextQuestion($"q{i}")).ToArray();

        Assert.Equal(new[] { CampaignEntryValidator.SURVEY_QUESTIONS_COUNT }, SurveyErrors(questions));
    }

    [Fact]
    public void Validate_ShouldPass_WhenSurveyHas10Questions()
    {
        Assert.Empty(SurveyErrors(Enumerable.Range(1, 10).Select(i => TextQuestion($"q{i}")).ToArray()));
    }

    [Fact]
    public void Validate_ShouldFail_WhenQuestionIdsAreRepeated()
    {
        var errors = SurveyErrors(TextQuestion("q1"), TextQuestion("q1"));

        Assert.Contains("survey.questions[0].id: identificador repetido", errors);
        Assert.Contains("survey.questions[1].id: identificador repetido", errors);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("q 1")]
    [InlineData("q1!")]
    [InlineData("abcdefghijklmnopqrstu")] // 21 characters
    public void Validate_ShouldFail_WhenQuestionIdIsInvalid(string id)
    {
        Assert.Contains("survey.questions[0].id: informe um identificador de 1 a 20 caracteres (letras, números, _ ou -)",
            SurveyErrors(TextQuestion(id)));
    }

    [Fact]
    public void Validate_ShouldPass_WhenQuestionIdHas20AllowedCharacters()
    {
        Assert.Empty(SurveyErrors(TextQuestion("Ab_9-abcdefghijklmno")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("checkbox")]
    [InlineData("SINGLE")] // lower-cased by CampaignEntryService, not by the validator
    public void Validate_ShouldFail_WhenQuestionKindIsInvalid(string kind)
    {
        var question = TextQuestion("q1");
        question.Kind = kind;

        Assert.Contains("survey.questions[0].kind: use text, single ou multiple", SurveyErrors(question));
    }

    [Theory]
    [InlineData(EntrySurveyQuestionKinds.SINGLE, 0)]
    [InlineData(EntrySurveyQuestionKinds.SINGLE, 1)]
    [InlineData(EntrySurveyQuestionKinds.MULTIPLE, 1)]
    [InlineData(EntrySurveyQuestionKinds.MULTIPLE, 11)]
    public void Validate_ShouldFail_WhenChoiceQuestionHasLessThan2OrMoreThan10Options(string kind, int options)
    {
        Assert.Contains("survey.questions[0].options: inclua de 2 a 10 opções", SurveyErrors(ChoiceQuestion("q1", kind, options)));
    }

    [Fact]
    public void Validate_ShouldFail_WhenChoiceQuestionHasNullOptions()
    {
        var question = ChoiceQuestion("q1");
        question.Options = null;

        Assert.Contains("survey.questions[0].options: inclua de 2 a 10 opções", SurveyErrors(question));
    }

    [Fact]
    public void Validate_ShouldFail_WhenTextQuestionHasOptions()
    {
        var question = TextQuestion("q1");
        question.Options = new List<EntrySurveyOptionInfo> { new() { Id = "o1", Text = "A" }, new() { Id = "o2", Text = "B" } };

        Assert.Equal(new[] { "survey.questions[0].options: uma pergunta de texto não tem opções" }, SurveyErrors(question));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void Validate_ShouldFail_WhenQuestionTextIsBlank(string text)
    {
        Assert.Contains("survey.questions[0].text: informe a pergunta", SurveyErrors(TextQuestion("q1", text)));
    }

    [Fact]
    public void Validate_ShouldEnforceQuestionTextLimitOf300()
    {
        Assert.Empty(SurveyErrors(TextQuestion("q1", new string('p', 300))));
        Assert.Contains("survey.questions[0].text: a pergunta deve ter no máximo 300 caracteres",
            SurveyErrors(TextQuestion("q1", new string('p', 301))));
    }

    [Fact]
    public void Validate_ShouldEnforceOptionTextLimitOf100()
    {
        var ok = ChoiceQuestion("q1");
        ok.Options[0].Text = new string('o', 100);
        Assert.Empty(SurveyErrors(ok));

        var tooLong = ChoiceQuestion("q1");
        tooLong.Options[1].Text = new string('o', 101);
        Assert.Contains("survey.questions[0].options[1].text: a opção deve ter no máximo 100 caracteres", SurveyErrors(tooLong));
    }

    [Fact]
    public void Validate_ShouldFail_WhenOptionIsBlankOrHasRepeatedId()
    {
        var question = ChoiceQuestion("q1", options: 3);
        question.Options[1].Id = "o1";
        question.Options[2].Text = " ";

        var errors = SurveyErrors(TextQuestion("q0"), question);

        Assert.Contains("survey.questions[1].options[0].id: identificador repetido", errors);
        Assert.Contains("survey.questions[1].options[1].id: identificador repetido", errors);
        Assert.Contains("survey.questions[1].options[2].text: informe a opção", errors);
    }

    [Fact]
    public void Validate_ShouldFail_WhenSurveyInstructionsHave501Characters()
    {
        Assert.Contains(CampaignEntryValidator.INSTRUCTIONS_TOO_LONG,
            Errors(OfType(EntryActionType.Survey, d => d.Instructions = new string('i', 501))));
    }
}
