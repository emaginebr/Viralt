using System;
using System.Linq;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Viralt.DTO.Settings;
using Viralt.Infra.AppServices;
using Viralt.Infra.Interfaces.AppServices;

namespace Viralt.API.Controllers;

/// <summary>
/// Preview of the e-mail templates with the sample data of <c>EmailTemplates/README.md</c>
/// (feature 010, T030, research R12). <b>Development only</b>: in any other environment every call
/// answers 404, as if the route did not exist.
/// </summary>
[ApiController]
[Route("api/dev/email-preview")]
public class DevEmailPreviewController : ControllerBase
{
    private readonly IWebHostEnvironment _environment;
    private readonly IOptions<FrontendSetting> _frontendSetting;

    public DevEmailPreviewController(IWebHostEnvironment environment, IOptions<FrontendSetting> frontendSetting)
    {
        _environment = environment;
        _frontendSetting = frontendSetting;
    }

    /// <summary>Ids of the templates and their languages.</summary>
    [HttpGet]
    public IActionResult List()
    {
        if (!_environment.IsDevelopment())
            return NotFound();
        var service = CreateService();
        return Ok(EmailTemplateIds.ALL.Select(id => new { templateId = id, languages = service.GetLanguages(id) }));
    }

    /// <summary>
    /// Renders <paramref name="templateId"/> in <paramref name="lang"/> (falls back to pt) as
    /// <c>format=html</c> (default) or <c>format=text</c> (with the subject on the first line).
    /// <c>variant=alt</c> leaves the optional parts empty (welcome without confirmation, invite
    /// without the inviter's name). Unknown template → 404.
    /// </summary>
    [HttpGet("{templateId}")]
    public IActionResult Preview(string templateId, [FromQuery] string lang = "pt", [FromQuery] string format = "html",
        [FromQuery] string variant = null)
    {
        if (!_environment.IsDevelopment())
            return NotFound();
        if (!EmailTemplateIds.ALL.Contains(templateId))
            return NotFound();

        var rendered = CreateService().Render(templateId, lang,
            EmailTemplateSamples.GetFields(templateId, lang, string.Equals(variant, "alt", StringComparison.OrdinalIgnoreCase)));

        return string.Equals(format, "text", StringComparison.OrdinalIgnoreCase)
            ? Content($"Assunto: {rendered.Subject}\n\n{rendered.Text}", "text/plain; charset=utf-8", Encoding.UTF8)
            : Content(rendered.Html, "text/html; charset=utf-8", Encoding.UTF8);
    }

    /// <summary>Embedded templates with <c>siteUrl</c> = <c>Frontend__BaseUrl</c>, or the sample site when it is empty.</summary>
    private EmailTemplateService CreateService()
    {
        var baseUrl = _frontendSetting.Value?.BaseUrl;
        return new EmailTemplateService(Options.Create(new FrontendSetting
        {
            BaseUrl = string.IsNullOrWhiteSpace(baseUrl) ? EmailTemplateSamples.SITE_URL : baseUrl
        }));
    }
}
