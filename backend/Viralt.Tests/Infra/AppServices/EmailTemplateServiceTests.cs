using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using Viralt.DTO.Settings;
using Viralt.Infra.AppServices;
using Viralt.Infra.Interfaces.AppServices;

namespace Viralt.Tests.Infra.AppServices;

/// <summary>
/// T031 (feature 010, US7, research R1/R2/R12) — <see cref="EmailTemplateService"/>: every embedded
/// template renders in every supported language with the sample data (and with the optional parts
/// empty) without any leftover <c>{{</c>, with subject, HTML and text; escape of the fields; raw
/// <c>{{{ }}}</c>; <c>{{#}}</c>/<c>{{^}}</c> blocks; missing field → <see cref="EmailTemplateException"/>;
/// unknown language → pt; organizer templates only in pt.
/// </summary>
public class EmailTemplateServiceTests
{
    private const string SiteUrl = EmailTemplateSamples.SITE_URL;

    private static readonly string[] OrganizerTemplates =
    {
        EmailTemplateIds.ACCOUNT_WELCOME, EmailTemplateIds.ACCOUNT_CONFIRM_EMAIL,
        EmailTemplateIds.PASSWORD_RESET, EmailTemplateIds.PASSWORD_CHANGED,
        // Feature 016: invite to a team (pt only, like the organizer e-mails).
        EmailTemplateIds.TEAM_INVITE,
        // Feature 017: plan and payment e-mails (pt only).
        EmailTemplateIds.PAYMENT_CONFIRMED, EmailTemplateIds.PAYMENT_PENDING, EmailTemplateIds.PAYMENT_OVERDUE,
        EmailTemplateIds.PLAN_DOWNGRADED, EmailTemplateIds.SUBSCRIPTION_CANCELED
    };

    private static readonly string[] ParticipantTemplates =
    {
        EmailTemplateIds.PARTICIPANT_CONFIRM_EMAIL, EmailTemplateIds.PARTICIPANT_WELCOME,
        EmailTemplateIds.FRIEND_INVITE, EmailTemplateIds.WINNER_NOTIFICATION
    };

    private static readonly Dictionary<string, string> HtmlLang = new()
    {
        ["pt"] = "pt-BR",
        ["en"] = "en",
        ["es"] = "es"
    };

    private readonly EmailTemplateService _sut = new(Options.Create(new FrontendSetting { BaseUrl = SiteUrl + "/" }));

    public static IEnumerable<object[]> AllTemplatesAndLanguages()
    {
        foreach (var id in OrganizerTemplates)
            foreach (var alternative in new[] { false, true })
                yield return new object[] { id, "pt", alternative };
        foreach (var id in ParticipantTemplates)
            foreach (var language in new[] { "pt", "en", "es" })
                foreach (var alternative in new[] { false, true })
                    yield return new object[] { id, language, alternative };
    }

    private RenderedEmail RenderSample(string id, string language, bool alternative = false) =>
        _sut.Render(id, language, EmailTemplateSamples.GetFields(id, language, alternative));

    private static int Count(string text, string value) => Regex.Matches(text, Regex.Escape(value)).Count;

    // ---------- every template × language ----------

    [Fact]
    public void All_ShouldListTheFifteenTemplatesOfTheDataModel()
    {
        // 8 of feature 010 + access-token-expiring (feature 013) + team-invite (feature 016)
        // + 5 plan/payment e-mails (feature 017).
        Assert.Equal(15, EmailTemplateIds.ALL.Count);
        Assert.Equal(OrganizerTemplates.Concat(ParticipantTemplates).Append(EmailTemplateIds.ACCESS_TOKEN_EXPIRING).OrderBy(x => x),
            EmailTemplateIds.ALL.OrderBy(x => x));
    }

    [Theory]
    [MemberData(nameof(AllTemplatesAndLanguages))]
    public void Render_ShouldProduceCompleteEmail_WhenSampleDataIsUsed(string id, string language, bool alternative)
    {
        var rendered = RenderSample(id, language, alternative);

        // Subject: one non-empty plain-text line.
        Assert.False(string.IsNullOrWhiteSpace(rendered.Subject));
        Assert.DoesNotContain("\n", rendered.Subject);
        Assert.DoesNotContain("&amp;", rendered.Subject);

        // Nothing of the template syntax left anywhere.
        Assert.DoesNotContain("{{", rendered.Subject);
        Assert.DoesNotContain("{{", rendered.Html);
        Assert.DoesNotContain("{{", rendered.Text);

        // HTML: full document of the right language, one <title> (the layout's), metas taken out.
        Assert.False(string.IsNullOrWhiteSpace(rendered.Html));
        Assert.Contains("<html", rendered.Html);
        Assert.Contains("</html>", rendered.Html);
        Assert.Contains($"lang=\"{HtmlLang[language]}\"", rendered.Html);
        Assert.Equal(1, Count(rendered.Html, "<title>"));
        Assert.DoesNotContain("name=\"preheader\"", rendered.Html);
        Assert.DoesNotContain("name=\"reason\"", rendered.Html);
        Assert.Contains(SiteUrl + "/assets/brand/", rendered.Html); // siteUrl without the final slash

        // Text version present.
        Assert.False(string.IsNullOrWhiteSpace(rendered.Text));
        Assert.DoesNotContain("<p", rendered.Text);
        Assert.DoesNotContain("\r", rendered.Text);
    }

    [Theory]
    [MemberData(nameof(AllTemplatesAndLanguages))]
    public void Render_ShouldEscapeAmpersandInHtmlAndKeepItPlainInSubjectAndText(string id, string language, bool alternative)
    {
        var fields = EmailTemplateSamples.GetFields(id, language, alternative);
        if (!fields.ContainsKey("campaignTitle"))
            return; // organizer templates have no campaign title

        var rendered = _sut.Render(id, language, fields);

        Assert.Contains("Kit Verão &amp; Praia", rendered.Html);
        Assert.DoesNotContain("Kit Verão & Praia", rendered.Html);
        Assert.Contains("Kit Verão & Praia", rendered.Text);
        // Accented letters stay UTF-8 (never numeric/named entities).
        Assert.DoesNotContain("&#227;", rendered.Html);
        Assert.DoesNotContain("&atilde;", rendered.Html);
    }

    [Theory]
    [InlineData(EmailTemplateIds.ACCOUNT_WELCOME, "Boas-vindas ao Viralt! Confirme seu e-mail")]
    [InlineData(EmailTemplateIds.ACCOUNT_CONFIRM_EMAIL, "Confirme seu e-mail no Viralt")]
    [InlineData(EmailTemplateIds.PASSWORD_RESET, "Redefina sua senha do Viralt")]
    [InlineData(EmailTemplateIds.PASSWORD_CHANGED, "Sua senha do Viralt foi alterada")]
    [InlineData(EmailTemplateIds.PARTICIPANT_CONFIRM_EMAIL, "Confirme seu e-mail na campanha Kit Verão & Praia")]
    [InlineData(EmailTemplateIds.PARTICIPANT_WELCOME, "Inscrição feita na campanha Kit Verão & Praia")]
    [InlineData(EmailTemplateIds.FRIEND_INVITE, "Ana Souza convidou você para Kit Verão & Praia")]
    [InlineData(EmailTemplateIds.WINNER_NOTIFICATION, "Você ganhou na campanha Kit Verão & Praia!")]
    [InlineData(EmailTemplateIds.PAYMENT_CONFIRMED, "Pagamento confirmado: plano Business ativo")]
    [InlineData(EmailTemplateIds.PAYMENT_PENDING, "Sua renovação do plano Business está disponível para pagamento")]
    [InlineData(EmailTemplateIds.PAYMENT_OVERDUE, "o pagamento do plano Business está em atraso")]
    [InlineData(EmailTemplateIds.PLAN_DOWNGRADED, "Sua conta voltou para o plano Gratuito")]
    [InlineData(EmailTemplateIds.SUBSCRIPTION_CANCELED, "Assinatura do plano Business cancelada")]
    public void Render_ShouldUseTheDocumentedPortugueseSubject(string id, string expected)
    {
        Assert.Equal(expected, RenderSample(id, "pt").Subject);
    }

    [Theory]
    [InlineData(EmailTemplateIds.ACCOUNT_WELCOME, EmailTemplateSamples.ACCOUNT_CONFIRM_LINK)]
    [InlineData(EmailTemplateIds.ACCOUNT_CONFIRM_EMAIL, EmailTemplateSamples.ACCOUNT_CONFIRM_LINK)]
    [InlineData(EmailTemplateIds.PASSWORD_RESET, EmailTemplateSamples.RESET_LINK)]
    [InlineData(EmailTemplateIds.PARTICIPANT_CONFIRM_EMAIL, EmailTemplateSamples.PARTICIPANT_CONFIRM_LINK)]
    [InlineData(EmailTemplateIds.PARTICIPANT_WELCOME, EmailTemplateSamples.REFERRAL_LINK)]
    [InlineData(EmailTemplateIds.FRIEND_INVITE, EmailTemplateSamples.REFERRAL_LINK)]
    public void Render_ShouldPutTheLinkInHtmlAndText(string id, string link)
    {
        var rendered = RenderSample(id, "pt");

        Assert.Contains($"href=\"{link}\"", rendered.Html);
        Assert.Contains(link, rendered.Text);
    }

    [Fact]
    public void Render_ShouldNotCarryDirectAccessLink_WhenPasswordChanged()
    {
        var rendered = RenderSample(EmailTemplateIds.PASSWORD_CHANGED, "pt");

        Assert.Contains(EmailTemplateSamples.FORGOT_LINK, rendered.Html);
        Assert.Contains(EmailTemplateSamples.FORGOT_LINK, rendered.Text);
        Assert.Contains(EmailTemplateSamples.CHANGED_AT, rendered.Text);
        foreach (var text in new[] { rendered.Html, rendered.Text })
        {
            Assert.DoesNotContain("reset-password", text);
            Assert.DoesNotContain("token=", text);
            Assert.DoesNotContain("code=", text);
        }
    }

    // ---------- optional parts ----------

    [Theory]
    [InlineData("pt")]
    [InlineData("en")]
    [InlineData("es")]
    public void Render_ShouldShowConfirmationBlockOfWelcome_OnlyWhenConfirmLinkIsFilled(string language)
    {
        var withBlock = RenderSample(EmailTemplateIds.PARTICIPANT_WELCOME, language);
        var without = RenderSample(EmailTemplateIds.PARTICIPANT_WELCOME, language, alternative: true);

        Assert.Contains(EmailTemplateSamples.PARTICIPANT_CONFIRM_LINK, withBlock.Html);
        Assert.Contains(EmailTemplateSamples.PARTICIPANT_CONFIRM_LINK, withBlock.Text);
        Assert.DoesNotContain("confirm-email", without.Html);
        Assert.DoesNotContain("confirm-email", without.Text);
        // The referral link and the organizer's text are in both.
        Assert.Contains(EmailTemplateSamples.REFERRAL_LINK, without.Html);
        Assert.Contains(EmailTemplateSamples.GetFields(EmailTemplateIds.PARTICIPANT_WELCOME, language)["bodyText"], without.Text);
    }

    [Fact]
    public void Render_ShouldUseNeutralGreeting_WhenInviterNameIsEmpty()
    {
        var rendered = RenderSample(EmailTemplateIds.FRIEND_INVITE, "pt", alternative: true);

        Assert.Equal("Um convite para você: Kit Verão & Praia", rendered.Subject);
        Assert.DoesNotContain(EmailTemplateSamples.PARTICIPANT_NAME, rendered.Html);
        Assert.DoesNotContain(EmailTemplateSamples.PARTICIPANT_NAME, rendered.Text);
    }

    [Fact]
    public void Render_ShouldUseOrganizerSubject_WhenWelcomeSubjectIsFilled()
    {
        var fields = new Dictionary<string, string>(EmailTemplateSamples.GetFields(EmailTemplateIds.PARTICIPANT_WELCOME, "pt"))
        {
            ["subject"] = "Promo <b>quente</b> & \"já\""
        };

        var rendered = _sut.Render(EmailTemplateIds.PARTICIPANT_WELCOME, "pt", fields);

        Assert.Equal("Promo <b>quente</b> & \"já\"", rendered.Subject);
        Assert.Contains("<title>Promo &lt;b&gt;quente&lt;/b&gt; &amp; &quot;já&quot;</title>", rendered.Html);
        Assert.DoesNotContain("<b>quente</b>", rendered.Html);
    }

    // ---------- escape ----------

    [Fact]
    public void Render_ShouldEscapeLessThanAmpersandAndQuotesOfName_InHtmlOnly()
    {
        const string name = "Ana <script>alert(\"x\")</script> & 'Bia' Ção";
        var fields = new Dictionary<string, string>(EmailTemplateSamples.GetFields(EmailTemplateIds.PARTICIPANT_CONFIRM_EMAIL, "pt"))
        {
            ["name"] = name
        };

        var rendered = _sut.Render(EmailTemplateIds.PARTICIPANT_CONFIRM_EMAIL, "pt", fields);

        Assert.Contains("Ana &lt;script&gt;alert(&quot;x&quot;)&lt;/script&gt; &amp; &#39;Bia&#39; Ção", rendered.Html);
        Assert.DoesNotContain("<script>", rendered.Html);
        Assert.Contains(name, rendered.Text); // the text version is never HTML
    }

    [Fact]
    public void Render_ShouldDecodeTheSubject_WhenCampaignTitleHasMarkup()
    {
        var fields = new Dictionary<string, string>(EmailTemplateSamples.GetFields(EmailTemplateIds.WINNER_NOTIFICATION, "pt"))
        {
            ["campaignTitle"] = "<i>Kit</i> & \"Praia\""
        };

        var rendered = _sut.Render(EmailTemplateIds.WINNER_NOTIFICATION, "pt", fields);

        Assert.Equal("Você ganhou na campanha <i>Kit</i> & \"Praia\"!", rendered.Subject);
        Assert.Contains("&lt;i&gt;Kit&lt;/i&gt; &amp; &quot;Praia&quot;", rendered.Html);
        Assert.DoesNotContain("<i>Kit</i>", rendered.Html);
    }

    // ---------- engine (custom templates) ----------

    private static EmailTemplateService Engine(string html, string text, string language = "pt") =>
        new(new Dictionary<string, string>
        {
            [$"{language}/t.html"] = html,
            [$"{language}/t.txt"] = text
        });

    [Fact]
    public void Render_ShouldInsertTripleBraceFieldRaw_AndEscapeDoubleBraceField()
    {
        var sut = Engine("<title>T</title><div>{{{raw}}}</div><p>{{raw}}</p>", "{{{raw}}}|{{raw}}");

        var rendered = sut.Render("t", "pt", new Dictionary<string, string> { ["raw"] = "<b>a & b</b>" });

        Assert.Contains("<div><b>a & b</b></div>", rendered.Html);
        Assert.Contains("<p>&lt;b&gt;a &amp; b&lt;/b&gt;</p>", rendered.Html);
        Assert.Equal("<b>a & b</b>|<b>a & b</b>\n", rendered.Text);
    }

    [Theory]
    [InlineData("valor", "<i>valor</i>", "[valor]")]
    [InlineData("", "<u>sem</u>", "sem")]
    [InlineData(null, "<u>sem</u>", "sem")]
    [InlineData("   ", "<u>sem</u>", "sem")]
    public void Render_ShouldApplyPositiveAndInvertedBlocks(string value, string expectedHtml, string expectedText)
    {
        var sut = Engine(
            "<title>T</title>{{#opt}}<i>{{opt}}</i>{{/opt}}{{^opt}}<u>sem</u>{{/opt}}",
            "{{#opt}}[{{opt}}]{{/opt}}{{^opt}}sem{{/opt}}");

        var rendered = sut.Render("t", "pt", new Dictionary<string, string> { ["opt"] = value });

        Assert.Equal(expectedHtml, rendered.Html);
        Assert.Equal(expectedText + "\n", rendered.Text);
    }

    [Fact]
    public void Render_ShouldNotRequireFieldsInsideHiddenBlock_NorTheBlockFieldItself()
    {
        var sut = Engine("<title>T</title>{{#opt}}{{inner}}{{/opt}}ok", "{{#opt}}{{inner}}{{/opt}}ok");

        var rendered = sut.Render("t", "pt", new Dictionary<string, string>());

        Assert.Equal("ok", rendered.Html);
        Assert.Equal("ok\n", rendered.Text);
    }

    [Fact]
    public void Render_ShouldKeepBracesOfValuesLiteral_WithoutReprocessingThem()
    {
        var sut = Engine("<title>{{a}}</title><p>{{a}}</p>", "{{a}}");

        var rendered = sut.Render("t", "pt", new Dictionary<string, string> { ["a"] = "{{b}}" });

        Assert.Equal("{{b}}", rendered.Subject);
        Assert.Equal("{{b}}\n", rendered.Text);
    }

    [Fact]
    public void Render_ShouldTurnLineBreaksIntoBr_WhenNl2brFilterIsUsed()
    {
        var sut = Engine("<title>T</title>{{t|nl2br}}", "{{t}}");

        var rendered = sut.Render("t", "pt", new Dictionary<string, string> { ["t"] = "a<\nb" });

        Assert.Equal("a&lt;<br>\nb", rendered.Html);
    }

    [Fact]
    public void Render_ShouldThrow_WhenFieldUsedByTemplateIsMissing()
    {
        var fields = new Dictionary<string, string>(EmailTemplateSamples.GetFields(EmailTemplateIds.PARTICIPANT_CONFIRM_EMAIL, "pt"));
        fields.Remove("campaignTitle");

        var ex = Assert.Throws<EmailTemplateException>(() =>
            _sut.Render(EmailTemplateIds.PARTICIPANT_CONFIRM_EMAIL, "pt", fields));

        Assert.Contains("campaignTitle", ex.Message);
    }

    [Fact]
    public void Render_ShouldThrow_WhenNoFieldIsSent()
    {
        Assert.Throws<EmailTemplateException>(() =>
            _sut.Render(EmailTemplateIds.WINNER_NOTIFICATION, "pt", new Dictionary<string, string>()));
    }

    [Fact]
    public void Render_ShouldAcceptNullValue_WhenTheKeyIsPresent()
    {
        var fields = new Dictionary<string, string>(EmailTemplateSamples.GetFields(EmailTemplateIds.WINNER_NOTIFICATION, "pt"))
        {
            ["prizeTitle"] = null
        };

        var rendered = _sut.Render(EmailTemplateIds.WINNER_NOTIFICATION, "pt", fields);

        Assert.DoesNotContain("{{", rendered.Html);
    }

    [Fact]
    public void Render_ShouldThrow_WhenSectionIsNotClosed()
    {
        var sut = Engine("<title>T</title>{{#opt}}x", "x");

        Assert.Throws<EmailTemplateException>(() =>
            sut.Render("t", "pt", new Dictionary<string, string> { ["opt"] = "1" }));
    }

    [Fact]
    public void Render_ShouldThrow_WhenHtmlHasNoTitle()
    {
        var sut = Engine("<p>sem assunto</p>", "x");

        Assert.Throws<EmailTemplateException>(() => sut.Render("t", "pt", new Dictionary<string, string>()));
    }

    // ---------- languages ----------

    [Theory]
    [InlineData("fr")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("xx-YY")]
    public void Render_ShouldFallBackToPortuguese_WhenLanguageIsUnknown(string language)
    {
        var rendered = RenderSample(EmailTemplateIds.WINNER_NOTIFICATION, language);

        Assert.Equal("Você ganhou na campanha Kit Verão & Praia!", rendered.Subject);
        Assert.Contains("lang=\"pt-BR\"", rendered.Html);
    }

    [Theory]
    [InlineData("EN", "en")]
    [InlineData(" es ", "es")]
    public void Render_ShouldIgnoreCaseAndSpaces_OfTheLanguage(string language, string expected)
    {
        var rendered = _sut.Render(EmailTemplateIds.WINNER_NOTIFICATION, language,
            EmailTemplateSamples.GetFields(EmailTemplateIds.WINNER_NOTIFICATION, expected));

        Assert.Contains($"lang=\"{expected}\"", rendered.Html);
    }

    [Fact]
    public void Render_ShouldUseDifferentTexts_PerParticipantLanguage()
    {
        var subjects = new[] { "pt", "en", "es" }
            .Select(l => RenderSample(EmailTemplateIds.PARTICIPANT_CONFIRM_EMAIL, l).Subject)
            .ToList();

        Assert.Equal(3, subjects.Distinct().Count());
    }

    [Theory]
    [InlineData(EmailTemplateIds.ACCOUNT_WELCOME)]
    [InlineData(EmailTemplateIds.ACCOUNT_CONFIRM_EMAIL)]
    [InlineData(EmailTemplateIds.PASSWORD_RESET)]
    [InlineData(EmailTemplateIds.PASSWORD_CHANGED)]
    [InlineData(EmailTemplateIds.PAYMENT_CONFIRMED)]
    [InlineData(EmailTemplateIds.PAYMENT_PENDING)]
    [InlineData(EmailTemplateIds.PAYMENT_OVERDUE)]
    [InlineData(EmailTemplateIds.PLAN_DOWNGRADED)]
    [InlineData(EmailTemplateIds.SUBSCRIPTION_CANCELED)]
    public void Render_ShouldUsePortuguese_ForOrganizerTemplatesInAnyLanguage(string id)
    {
        var pt = RenderSample(id, "pt");
        var en = RenderSample(id, "en");

        Assert.Equal(new[] { "pt" }, _sut.GetLanguages(id));
        Assert.Equal(pt.Subject, en.Subject);
        Assert.Contains("lang=\"pt-BR\"", en.Html);
    }

    [Fact]
    public void GetLanguages_ShouldListPtEnEs_ForParticipantTemplates_AndNothingForUnknownId()
    {
        foreach (var id in ParticipantTemplates)
            Assert.Equal(new[] { "en", "es", "pt" }, _sut.GetLanguages(id));
        Assert.Empty(_sut.GetLanguages("nao-existe"));
    }

    [Theory]
    [InlineData("nao-existe")]
    [InlineData("_layout")]
    [InlineData("")]
    [InlineData(null)]
    public void Render_ShouldThrow_WhenTemplateIsUnknown(string id)
    {
        Assert.Throws<EmailTemplateException>(() => _sut.Render(id, "pt", new Dictionary<string, string>()));
    }

    [Fact]
    public void Render_ShouldIgnoreReservedFieldsSentByCaller()
    {
        var fields = new Dictionary<string, string>(EmailTemplateSamples.GetFields(EmailTemplateIds.WINNER_NOTIFICATION, "pt"))
        {
            ["content"] = "<p>injetado</p>",
            ["siteUrl"] = "https://evil.example"
        };

        var rendered = _sut.Render(EmailTemplateIds.WINNER_NOTIFICATION, "pt", fields);

        Assert.DoesNotContain("injetado", rendered.Html);
        Assert.DoesNotContain("evil.example", rendered.Html);
    }
}
