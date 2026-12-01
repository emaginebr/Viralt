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
    [InlineData((int)EntryActionType.InstagramFollow)]
    [InlineData((int)EntryActionType.AddToCalendar)]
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
        dto.EntryType = (int)EntryActionType.InstagramFollow;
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
}
