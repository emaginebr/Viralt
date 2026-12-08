using Viralt.Domain.Validators;
using Viralt.DTO.Campaign;

namespace Viralt.Tests.Domain.Validators;

/// <summary>T019 — every rule of <see cref="CampaignEntryValidator"/> (contracts/entry-methods-api.md §1).</summary>
public class CampaignEntryValidatorTests
{
    private readonly CampaignEntryValidator _sut = new();

    private static CampaignEntryDefinitionInfo Valid() => new()
    {
        CampaignId = 12,
        EntryType = (int)EntryActionType.VisitPage,
        Title = "Visite nosso site",
        Entries = 3,
        UnlockAfterPoints = 0,
        TargetUrl = "https://exemplo.com"
    };

    private List<string> Errors(CampaignEntryDefinitionInfo dto) =>
        _sut.Validate(dto).Errors.Select(e => e.ErrorMessage).ToList();

    [Fact]
    public void Validate_ShouldPass_WhenVisitPageIsComplete()
    {
        Assert.True(_sut.Validate(Valid()).IsValid);
    }

    // ---------- entryType ----------

    [Theory]
    [InlineData(0)]
    [InlineData((int)EntryActionType.WooCommercePurchase)] // level 4 (feature 009: level 3 is enabled)
    [InlineData((int)EntryActionType.ShopifyPurchase)]
    [InlineData(999)]
    [InlineData(-1)]
    public void Validate_ShouldFail_WhenEntryTypeIsNotEnabled(int entryType)
    {
        var dto = Valid();
        dto.EntryType = entryType;

        Assert.Contains(CampaignEntryValidator.ENTRY_TYPE_UNAVAILABLE, Errors(dto));
    }

    // ---------- title ----------

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_ShouldFail_WhenTitleIsBlank(string title)
    {
        var dto = Valid();
        dto.Title = title;

        var errors = Errors(dto);
        Assert.Contains(CampaignEntryValidator.TITLE_REQUIRED, errors);
        Assert.DoesNotContain(CampaignEntryValidator.TITLE_TOO_LONG, errors);
    }

    [Fact]
    public void Validate_ShouldPass_WhenTitleHas300Characters()
    {
        var dto = Valid();
        dto.Title = new string('a', CampaignEntryValidator.TITLE_MAX_LENGTH);

        Assert.True(_sut.Validate(dto).IsValid);
    }

    [Fact]
    public void Validate_ShouldFail_WhenTitleHas301Characters()
    {
        var dto = Valid();
        dto.Title = new string('a', CampaignEntryValidator.TITLE_MAX_LENGTH + 1);

        Assert.Contains(CampaignEntryValidator.TITLE_TOO_LONG, Errors(dto));
    }

    // ---------- entries ----------

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Validate_ShouldFail_WhenEntriesIsBelowOne(int entries)
    {
        var dto = Valid();
        dto.Entries = entries;

        Assert.Contains(CampaignEntryValidator.ENTRIES_MIN, Errors(dto));
    }

    [Fact]
    public void Validate_ShouldPass_WhenEntriesIsOne()
    {
        var dto = Valid();
        dto.Entries = 1;

        Assert.True(_sut.Validate(dto).IsValid);
    }

    // ---------- unlockAfterPoints ----------

    [Fact]
    public void Validate_ShouldFail_WhenUnlockAfterPointsIsNegative()
    {
        var dto = Valid();
        dto.UnlockAfterPoints = -1;

        Assert.Contains(CampaignEntryValidator.UNLOCK_NEGATIVE, Errors(dto));
    }

    [Fact]
    public void Validate_ShouldPass_WhenOptionalEntryHasUnlockAfterPoints()
    {
        var dto = Valid();
        dto.UnlockAfterPoints = 4;

        Assert.True(_sut.Validate(dto).IsValid);
    }

    [Fact]
    public void Validate_ShouldFail_WhenMandatoryEntryHasUnlockAfterPoints()
    {
        var dto = Valid();
        dto.Mandatory = true;
        dto.UnlockAfterPoints = 2;

        Assert.Equal(new[] { CampaignEntryValidator.MANDATORY_WITH_UNLOCK }, Errors(dto));
    }

    [Fact]
    public void Validate_ShouldPass_WhenMandatoryEntryHasNoUnlock()
    {
        var dto = Valid();
        dto.Mandatory = true;
        dto.Daily = true;

        Assert.True(_sut.Validate(dto).IsValid);
    }

    // ---------- targetUrl (VisitPage) ----------

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Validate_ShouldFail_WhenVisitPageHasNoTargetUrl(string url)
    {
        var dto = Valid();
        dto.TargetUrl = url;

        Assert.Equal(new[] { CampaignEntryValidator.TARGET_URL_REQUIRED }, Errors(dto));
    }

    [Theory]
    [InlineData("exemplo.com")]
    [InlineData("/pagina")]
    [InlineData("ftp://exemplo.com")]
    [InlineData("javascript:alert(1)")]
    [InlineData("mailto:a@exemplo.com")]
    [InlineData("https://")]
    public void Validate_ShouldFail_WhenTargetUrlIsNotAbsoluteHttp(string url)
    {
        var dto = Valid();
        dto.TargetUrl = url;

        Assert.Equal(new[] { CampaignEntryValidator.TARGET_URL_INVALID }, Errors(dto));
    }

    [Theory]
    [InlineData("http://exemplo.com")]
    [InlineData("https://exemplo.com/caminho?a=1#x")]
    [InlineData("HTTPS://EXEMPLO.COM")]
    public void Validate_ShouldPass_WhenTargetUrlIsAbsoluteHttp(string url)
    {
        var dto = Valid();
        dto.TargetUrl = url;

        Assert.True(_sut.Validate(dto).IsValid);
    }

    [Fact]
    public void Validate_ShouldPass_WhenTargetUrlHas500Characters()
    {
        var dto = Valid();
        const string prefix = "https://exemplo.com/";
        dto.TargetUrl = prefix + new string('a', CampaignEntryValidator.TARGET_URL_MAX_LENGTH - prefix.Length);

        Assert.True(_sut.Validate(dto).IsValid);
    }

    [Fact]
    public void Validate_ShouldFail_WhenTargetUrlHas501Characters()
    {
        var dto = Valid();
        const string prefix = "https://exemplo.com/";
        dto.TargetUrl = prefix + new string('a', CampaignEntryValidator.TARGET_URL_MAX_LENGTH + 1 - prefix.Length);

        Assert.Equal(new[] { CampaignEntryValidator.TARGET_URL_TOO_LONG }, Errors(dto));
    }

    [Fact]
    public void Validate_ShouldNotRequireTargetUrl_WhenTypeIsNotVisitPage()
    {
        var dto = Valid();
        dto.EntryType = (int)EntryActionType.ShopifyPurchase; // level 4 (feature 009: level 3 is enabled)
        dto.TargetUrl = null;

        Assert.Equal(new[] { CampaignEntryValidator.ENTRY_TYPE_UNAVAILABLE }, Errors(dto));
    }

    [Fact]
    public void Validate_ShouldReportEveryError_WhenSeveralRulesFail()
    {
        var dto = new CampaignEntryDefinitionInfo
        {
            EntryType = (int)EntryActionType.VisitPage,
            Title = "",
            Entries = 0,
            UnlockAfterPoints = -1,
            TargetUrl = "nao-e-url"
        };

        var errors = Errors(dto);

        Assert.Contains(CampaignEntryValidator.TITLE_REQUIRED, errors);
        Assert.Contains(CampaignEntryValidator.ENTRIES_MIN, errors);
        Assert.Contains(CampaignEntryValidator.UNLOCK_NEGATIVE, errors);
        Assert.Contains(CampaignEntryValidator.TARGET_URL_INVALID, errors);
    }

    [Theory]
    [InlineData("https://exemplo.com", true)]
    [InlineData("http://localhost:3000/x", true)]
    [InlineData("exemplo.com", false)]
    [InlineData(null, false)]
    public void IsAbsoluteHttpUrl_ShouldMatchHttpAndHttpsOnly(string url, bool expected)
    {
        Assert.Equal(expected, CampaignEntryValidator.IsAbsoluteHttpUrl(url));
    }

    // ---------- feature 008: level 1 (link actions) ----------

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
        change?.Invoke(dto);
        return dto;
    }

    public static IEnumerable<object[]> LinkTypes() =>
        EntryActionTypes.LinkTypes.Select(t => new object[] { (int)t });

    [Fact]
    public void LinkTypes_ShouldHave35TypesAndEnabledShouldHave55()
    {
        // Feature 009: the 6 level 3 actions are enabled (41 → 47) and the survey joins the answer types.
        // Feature 011: Instagram follow (2) left the link types (36 → 35).
        Assert.Equal(35, EntryActionTypes.LinkTypes.Count);
        // Feature 010: confirm e-mail (50) and invite by e-mail (51) are enabled (47 → 49);
        // feature 011: the Instagram actions 52–57 are enabled (49 → 55).
        Assert.Equal(55, EntryActionTypes.Enabled.Count);
        Assert.Equal(
            new[] { EntryActionType.BonusFormField, EntryActionType.SecretCode, EntryActionType.CryptoWallet, EntryActionType.Survey },
            EntryActionTypes.AnswerTypes.OrderBy(t => t));
        Assert.All(EntryActionTypes.LinkTypes, t => Assert.Contains(t, EntryActionTypes.Enabled));
    }

    [Theory]
    [MemberData(nameof(LinkTypes))]
    public void Validate_ShouldPass_WhenLinkTypeHasAbsoluteHttpUrl(int entryType)
    {
        var dto = OfType((EntryActionType)entryType, d => d.TargetUrl = "https://instagram.com/viralt");

        Assert.True(_sut.Validate(dto).IsValid);
    }

    [Theory]
    [MemberData(nameof(LinkTypes))]
    public void Validate_ShouldFail_WhenLinkTypeHasNoTargetUrl(int entryType)
    {
        var dto = OfType((EntryActionType)entryType);

        Assert.Equal(new[] { CampaignEntryValidator.TARGET_URL_REQUIRED }, Errors(dto));
    }

    [Theory]
    [InlineData(EntryActionType.Facebook, "/perfil")]
    [InlineData(EntryActionType.YouTube, "youtube.com/@viralt")]
    [InlineData(EntryActionType.Discord, "ftp://discord.gg/abc")]
    [InlineData(EntryActionType.Spotify, "javascript:alert(1)")]
    public void Validate_ShouldFail_WhenLinkTypeHasRelativeOrNonHttpUrl(EntryActionType type, string url)
    {
        var dto = OfType(type, d => d.TargetUrl = url);

        Assert.Equal(new[] { CampaignEntryValidator.TARGET_URL_INVALID }, Errors(dto));
    }

    [Theory]
    [InlineData(EntryActionType.Facebook)]
    [InlineData(EntryActionType.Goodreads)]
    public void Validate_ShouldFail_WhenLinkTypeUrlHas501Characters(EntryActionType type)
    {
        const string prefix = "https://exemplo.com/";
        var dto = OfType(type, d => d.TargetUrl = prefix + new string('a', CampaignEntryValidator.TARGET_URL_MAX_LENGTH + 1 - prefix.Length));

        Assert.Equal(new[] { CampaignEntryValidator.TARGET_URL_TOO_LONG }, Errors(dto));
    }

    [Theory]
    // Feature 009: level 3 (3, 4, 5, 16, 46, 47) is enabled; only level 4 stays refused.
    [InlineData((int)EntryActionType.ShopifyPurchase)]
    [InlineData((int)EntryActionType.WooCommercePurchase)]
    public void Validate_ShouldRefuseType_WhenLevel4(int entryType)
    {
        var dto = OfType((EntryActionType)entryType, d => d.TargetUrl = "https://exemplo.com");

        Assert.Contains(CampaignEntryValidator.ENTRY_TYPE_UNAVAILABLE, Errors(dto));
    }

    // ---------- feature 008: 6 custom action ----------

    [Theory]
    [InlineData(null)]
    [InlineData("https://exemplo.com/regras")]
    public void Validate_ShouldPass_WhenCustomActionHasInstructions(string url)
    {
        var dto = OfType(EntryActionType.CreateYourOwn, d =>
        {
            d.Instructions = "Marque dois amigos no post";
            d.TargetUrl = url;
        });

        Assert.True(_sut.Validate(dto).IsValid);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_ShouldFail_WhenCustomActionHasNoInstructions(string instructions)
    {
        var dto = OfType(EntryActionType.CreateYourOwn, d => d.Instructions = instructions);

        Assert.Equal(new[] { CampaignEntryValidator.INSTRUCTIONS_REQUIRED }, Errors(dto));
    }

    [Fact]
    public void Validate_ShouldFail_WhenCustomActionInstructionsHas501Characters()
    {
        var dto = OfType(EntryActionType.CreateYourOwn,
            d => d.Instructions = new string('a', CampaignEntryValidator.INSTRUCTIONS_MAX_LENGTH + 1));

        Assert.Equal(new[] { CampaignEntryValidator.INSTRUCTIONS_TOO_LONG }, Errors(dto));
    }

    [Fact]
    public void Validate_ShouldFail_WhenCustomActionHasInvalidOptionalUrl()
    {
        var dto = OfType(EntryActionType.CreateYourOwn, d =>
        {
            d.Instructions = "Faça algo";
            d.TargetUrl = "ftp://exemplo.com";
        });

        Assert.Equal(new[] { CampaignEntryValidator.TARGET_URL_INVALID }, Errors(dto));
    }

    // ---------- feature 008: 7 bonus question ----------

    [Fact]
    public void Validate_ShouldPass_WhenBonusQuestionHas300Characters()
    {
        var dto = OfType(EntryActionType.BonusFormField,
            d => d.EntryLabel = new string('q', CampaignEntryValidator.QUESTION_MAX_LENGTH));

        Assert.True(_sut.Validate(dto).IsValid);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Validate_ShouldFail_WhenBonusQuestionIsBlank(string question)
    {
        var dto = OfType(EntryActionType.BonusFormField, d => d.EntryLabel = question);

        Assert.Equal(new[] { CampaignEntryValidator.QUESTION_REQUIRED }, Errors(dto));
    }

    [Fact]
    public void Validate_ShouldFail_WhenBonusQuestionHas301Characters()
    {
        var dto = OfType(EntryActionType.BonusFormField,
            d => d.EntryLabel = new string('q', CampaignEntryValidator.QUESTION_MAX_LENGTH + 1));

        Assert.Equal(new[] { CampaignEntryValidator.QUESTION_TOO_LONG }, Errors(dto));
    }

    // ---------- feature 008: 8 secret code ----------

    [Fact]
    public void Validate_ShouldPass_WhenSecretCodeIsSetWithHint()
    {
        var dto = OfType(EntryActionType.SecretCode, d =>
        {
            d.EntryValue = "VIRALT2026";
            d.Instructions = "O código está no fim do vídeo";
        });

        Assert.True(_sut.Validate(dto).IsValid);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_ShouldFail_WhenSecretCodeIsBlank(string code)
    {
        var dto = OfType(EntryActionType.SecretCode, d => d.EntryValue = code);

        Assert.Equal(new[] { CampaignEntryValidator.SECRET_CODE_REQUIRED }, Errors(dto));
    }

    [Fact]
    public void Validate_ShouldFail_WhenSecretCodeHas101Characters()
    {
        var dto = OfType(EntryActionType.SecretCode,
            d => d.EntryValue = new string('C', CampaignEntryValidator.SECRET_CODE_MAX_LENGTH + 1));

        Assert.Equal(new[] { CampaignEntryValidator.SECRET_CODE_TOO_LONG }, Errors(dto));
    }

    [Theory]
    [InlineData(" VIRALT")]
    [InlineData("VIRALT ")]
    public void Validate_ShouldFail_WhenSecretCodeHasSurroundingSpaces(string code)
    {
        var dto = OfType(EntryActionType.SecretCode, d => d.EntryValue = code);

        Assert.Equal(new[] { CampaignEntryValidator.SECRET_CODE_SPACES }, Errors(dto));
    }

    [Fact]
    public void Validate_ShouldFail_WhenSecretCodeHintHas501Characters()
    {
        var dto = OfType(EntryActionType.SecretCode, d =>
        {
            d.EntryValue = "VIRALT";
            d.Instructions = new string('i', CampaignEntryValidator.INSTRUCTIONS_MAX_LENGTH + 1);
        });

        Assert.Equal(new[] { CampaignEntryValidator.INSTRUCTIONS_TOO_LONG }, Errors(dto));
    }

    // ---------- feature 008: 22 crypto wallet ----------

    [Theory]
    [InlineData(null)]
    [InlineData("Ethereum")]
    public void Validate_ShouldPass_WhenWalletNetworkIsOptionalOrShort(string network)
    {
        var dto = OfType(EntryActionType.CryptoWallet, d => d.EntryLabel = network);

        Assert.True(_sut.Validate(dto).IsValid);
    }

    [Fact]
    public void Validate_ShouldFail_WhenWalletNetworkHas61Characters()
    {
        var dto = OfType(EntryActionType.CryptoWallet,
            d => d.EntryLabel = new string('n', CampaignEntryValidator.WALLET_NETWORK_MAX_LENGTH + 1));

        Assert.Equal(new[] { CampaignEntryValidator.WALLET_NETWORK_TOO_LONG }, Errors(dto));
    }

    // ---------- feature 008: 49 add to calendar ----------

    [Fact]
    public void Validate_ShouldPass_WhenCalendarHasTitleAndDates()
    {
        var dto = OfType(EntryActionType.AddToCalendar, d =>
        {
            d.EntryLabel = "Live de lançamento";
            d.EventStartAt = new DateTime(2026, 12, 20, 20, 0, 0);
            d.EventEndAt = new DateTime(2026, 12, 20, 22, 0, 0);
        });

        Assert.True(_sut.Validate(dto).IsValid);
    }

    [Fact]
    public void Validate_ShouldPass_WhenCalendarEndEqualsStart()
    {
        var at = new DateTime(2026, 12, 20, 20, 0, 0);
        var dto = OfType(EntryActionType.AddToCalendar, d =>
        {
            d.EventStartAt = at;
            d.EventEndAt = at;
        });

        Assert.True(_sut.Validate(dto).IsValid);
    }

    [Fact]
    public void Validate_ShouldPass_WhenCalendarHasNoDates()
    {
        // The campaign end rule needs the campaign: CampaignEntryService applies it.
        Assert.True(_sut.Validate(OfType(EntryActionType.AddToCalendar)).IsValid);
    }

    [Fact]
    public void Validate_ShouldFail_WhenCalendarEndIsBeforeStart()
    {
        var dto = OfType(EntryActionType.AddToCalendar, d =>
        {
            d.EventStartAt = new DateTime(2026, 12, 20, 20, 0, 0);
            d.EventEndAt = new DateTime(2026, 12, 20, 19, 59, 0);
        });

        Assert.Equal(new[] { CampaignEntryValidator.EVENT_END_BEFORE_START }, Errors(dto));
    }

    [Fact]
    public void Validate_ShouldFail_WhenCalendarTitleHas301Characters()
    {
        var dto = OfType(EntryActionType.AddToCalendar,
            d => d.EntryLabel = new string('t', CampaignEntryValidator.EVENT_TITLE_MAX_LENGTH + 1));

        Assert.Equal(new[] { CampaignEntryValidator.EVENT_TITLE_TOO_LONG }, Errors(dto));
    }

    [Theory]
    [InlineData((int)EntryActionType.AddToCalendar, false, false, false)]
    [InlineData((int)EntryActionType.AddToCalendar, true, false, true)]
    [InlineData((int)EntryActionType.AddToCalendar, false, true, true)]
    [InlineData((int)EntryActionType.VisitPage, false, false, true)]
    [InlineData((int)EntryActionType.SecretCode, false, false, true)]
    public void HasCalendarEnd_ShouldRequireAnEndOnlyForCalendar(int entryType, bool hasEventEnd, bool hasCampaignEnd, bool expected)
    {
        DateTime? eventEnd = hasEventEnd ? new DateTime(2026, 12, 20) : null;
        DateTime? campaignEnd = hasCampaignEnd ? new DateTime(2026, 12, 31) : null;

        Assert.Equal(expected, CampaignEntryValidator.HasCalendarEnd(entryType, eventEnd, campaignEnd));
    }
}
