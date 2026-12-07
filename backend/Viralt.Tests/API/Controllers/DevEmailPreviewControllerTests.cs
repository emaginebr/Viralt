using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Moq;
using Viralt.API.Controllers;
using Viralt.DTO.Settings;
using Viralt.Infra.AppServices;
using Viralt.Infra.Interfaces.AppServices;

namespace Viralt.Tests.API.Controllers;

/// <summary>
/// T030/T031 (feature 010, US7, research R12) — <see cref="DevEmailPreviewController"/>: 404 outside
/// Development; in Development the list of templates, HTML and text previews with the sample data,
/// <c>variant=alt</c> without the optional parts, unknown template → 404.
/// </summary>
public class DevEmailPreviewControllerTests
{
    private static DevEmailPreviewController Create(string environment, string baseUrl = null)
    {
        var env = new Mock<IWebHostEnvironment>();
        env.Setup(e => e.EnvironmentName).Returns(environment);
        return new DevEmailPreviewController(env.Object, Options.Create(new FrontendSetting { BaseUrl = baseUrl }));
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Docker")]
    [InlineData("Staging")]
    public void EveryRoute_ShouldAnswer404_OutsideDevelopment(string environment)
    {
        var sut = Create(environment);

        Assert.IsType<NotFoundResult>(sut.List());
        Assert.IsType<NotFoundResult>(sut.Preview(EmailTemplateIds.ACCOUNT_WELCOME));
        Assert.IsType<NotFoundResult>(sut.Preview(EmailTemplateIds.PARTICIPANT_WELCOME, "en", "text", "alt"));
    }

    [Fact]
    public void Preview_ShouldRenderHtml_ByDefault()
    {
        var result = Assert.IsType<ContentResult>(Create("Development").Preview(EmailTemplateIds.WINNER_NOTIFICATION));

        Assert.StartsWith("text/html", result.ContentType);
        Assert.Contains("<html", result.Content);
        Assert.Contains("Kit Verão &amp; Praia", result.Content);
        Assert.DoesNotContain("{{", result.Content);
        // Without Frontend__BaseUrl the sample site is used for the logo.
        Assert.Contains(EmailTemplateSamples.SITE_URL + "/assets/brand/", result.Content);
    }

    [Fact]
    public void Preview_ShouldRenderTextWithTheSubjectOnTheFirstLine()
    {
        var result = Assert.IsType<ContentResult>(Create("Development").Preview(EmailTemplateIds.WINNER_NOTIFICATION, "en", "text"));

        Assert.StartsWith("text/plain", result.ContentType);
        var firstLine = result.Content.Split('\n')[0];
        Assert.StartsWith("Assunto: ", firstLine);
        Assert.Contains("Kit Verão & Praia", firstLine);
        Assert.DoesNotContain("<html", result.Content);
        Assert.DoesNotContain("{{", result.Content);
    }

    [Fact]
    public void Preview_ShouldUseFrontendBaseUrl_WhenConfigured()
    {
        var result = Assert.IsType<ContentResult>(Create("Development", "https://local.viralt/").Preview(EmailTemplateIds.ACCOUNT_WELCOME));

        Assert.Contains("https://local.viralt/assets/brand/", result.Content);
    }

    [Fact]
    public void Preview_ShouldHideTheConfirmationBlock_WhenVariantIsAlt()
    {
        var sut = Create("Development");

        var normal = Assert.IsType<ContentResult>(sut.Preview(EmailTemplateIds.PARTICIPANT_WELCOME));
        var alt = Assert.IsType<ContentResult>(sut.Preview(EmailTemplateIds.PARTICIPANT_WELCOME, variant: "ALT"));

        Assert.Contains(EmailTemplateSamples.PARTICIPANT_CONFIRM_LINK, normal.Content);
        Assert.DoesNotContain("confirm-email", alt.Content);
    }

    [Theory]
    [InlineData("nao-existe")]
    [InlineData("_layout")]
    public void Preview_ShouldAnswer404_WhenTemplateIsUnknown(string id)
    {
        Assert.IsType<NotFoundResult>(Create("Development").Preview(id));
    }

    [Fact]
    public void List_ShouldReturnEveryTemplate_InDevelopment()
    {
        var ok = Assert.IsType<OkObjectResult>(Create("Development").List());

        var items = Assert.IsAssignableFrom<IEnumerable<object>>(ok.Value).ToList();
        Assert.Equal(EmailTemplateIds.ALL.Count, items.Count);
    }

    [Fact]
    public void Preview_ShouldRenderEveryTemplateInEveryLanguageAndFormat()
    {
        var sut = Create("Development");
        foreach (var id in EmailTemplateIds.ALL)
            foreach (var lang in new[] { "pt", "en", "es" })
                foreach (var format in new[] { "html", "text" })
                    foreach (var variant in new[] { null, "alt" })
                    {
                        var result = Assert.IsType<ContentResult>(sut.Preview(id, lang, format, variant));
                        Assert.DoesNotContain("{{", result.Content);
                    }
    }
}
