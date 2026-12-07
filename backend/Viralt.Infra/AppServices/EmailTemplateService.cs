using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using Viralt.Domain.Utils;
using Viralt.DTO.Settings;
using Viralt.Infra.Interfaces.AppServices;

namespace Viralt.Infra.AppServices;

/// <summary>
/// Renders the e-mail templates embedded from <c>EmailTemplates/{pt,en,es}/</c> (feature 010, research
/// R1/R2 and the engine contract of <c>docs/design/email/README.md</c> §3). Singleton: every template
/// is read once, at construction. Steps: blocks, then every field in a single pass over the body
/// (<c>{id}.html</c> and <c>{id}.txt</c>); <c>&lt;title&gt;</c>, <c>&lt;meta name="preheader"&gt;</c>
/// and <c>&lt;meta name="reason"&gt;</c> are taken out of the rendered HTML body (HtmlDecode) and the
/// layout of the same language receives the reserved fields <c>content</c>, <c>subject</c>,
/// <c>preheader</c>, <c>reason</c> and <c>siteUrl</c> (<c>Frontend__BaseUrl</c> without the final slash).
/// </summary>
public class EmailTemplateService : IEmailTemplateService
{
    public const string DEFAULT_LANGUAGE = "pt";
    public const string LAYOUT_ID = "_layout";
    /// <summary>Resource prefix set by the <c>LogicalName</c> of the csproj.</summary>
    public const string RESOURCE_PREFIX = "EmailTemplates/";

    /// <summary>Reserved fields of the layout, filled by the engine (never by the caller).</summary>
    public const string CONTENT_FIELD = "content";
    public const string SUBJECT_FIELD = "subject";
    public const string PREHEADER_FIELD = "preheader";
    public const string REASON_FIELD = "reason";
    public const string SITE_URL_FIELD = "siteUrl";

    private const string HTML = ".html";
    private const string TEXT = ".txt";

    private static readonly Regex SECTION = new(
        @"\{\{([#^])\s*([A-Za-z0-9_]+)\s*\}\}(.*?)\{\{/\s*\2\s*\}\}",
        RegexOptions.Singleline | RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex VARIABLE = new(
        @"\{\{\{\s*([A-Za-z0-9_]+)\s*\}\}\}|\{\{\s*([A-Za-z0-9_]+)\s*(?:\|\s*(nl2br)\s*)?\}\}",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex TITLE = new(
        @"<title>(.*?)</title>\s*",
        RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex PREHEADER = MetaPattern("preheader");
    private static readonly Regex REASON = MetaPattern("reason");

    private static Regex MetaPattern(string name) => new(
        $@"<meta\s+name=""{name}""\s+content=""(.*?)""\s*/?>\s*",
        RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>language → file name (e.g. <c>account-welcome.html</c>) → content.</summary>
    private readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> _templates;
    private readonly string _siteUrl;

    /// <summary>Embedded templates without <c>siteUrl</c> (empty): tests and tools.</summary>
    public EmailTemplateService() : this(LoadEmbedded(typeof(EmailTemplateService).Assembly)) { }

    /// <summary>Embedded templates; <c>siteUrl</c> = <c>Frontend__BaseUrl</c> without the final slash.</summary>
    public EmailTemplateService(IOptions<FrontendSetting> frontendSetting)
        : this(LoadEmbedded(typeof(EmailTemplateService).Assembly), frontendSetting?.Value?.BaseUrl) { }

    /// <param name="files">Relative path (<c>pt/account-welcome.html</c>) → content. Used by tests.</param>
    /// <param name="siteUrl">Base of the site for the layout (logo, footer link).</param>
    public EmailTemplateService(IReadOnlyDictionary<string, string> files, string siteUrl = null)
    {
        _siteUrl = (siteUrl ?? string.Empty).Trim().TrimEnd('/');
        var templates = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (path, content) in files)
        {
            var normalized = path.Replace('\\', '/').Trim('/');
            var slash = normalized.IndexOf('/');
            if (slash <= 0)
                continue;
            var language = normalized[..slash].ToLowerInvariant();
            var file = normalized[(slash + 1)..];
            if (!templates.TryGetValue(language, out var byFile))
                templates[language] = byFile = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            byFile[file] = content;
        }
        _templates = templates.ToDictionary(
            kv => kv.Key,
            kv => (IReadOnlyDictionary<string, string>)kv.Value,
            StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyCollection<string> GetLanguages(string templateId) =>
        _templates
            .Where(kv => kv.Value.ContainsKey(templateId + HTML) && kv.Value.ContainsKey(templateId + TEXT))
            .Select(kv => kv.Key)
            .OrderBy(language => language, StringComparer.Ordinal)
            .ToList();

    public RenderedEmail Render(string templateId, string language, IReadOnlyDictionary<string, string> fields)
    {
        if (string.IsNullOrWhiteSpace(templateId))
            throw new EmailTemplateException("Modelo de e-mail não informado.");
        fields ??= new Dictionary<string, string>();

        var files = ResolveLanguage(templateId, language);

        // 1–2. Blocks and fields of the body (HTML with escape, text without).
        var htmlBody = Apply(templateId, files[templateId + HTML], fields, html: true);
        var textBody = Apply(templateId, files[templateId + TEXT], fields, html: false);

        // 3. Subject, preheader and reason come out of the rendered HTML body (decoded to plain text).
        var subject = NormalizeSubject(Extract(TITLE, ref htmlBody)
            ?? throw new EmailTemplateException($"O modelo {templateId} não tem <title> (assunto)."));
        var preheader = NormalizeSubject(Extract(PREHEADER, ref htmlBody) ?? string.Empty);
        var reason = NormalizeSubject(Extract(REASON, ref htmlBody) ?? string.Empty);

        // 4–5. Layout of the same language with the reserved fields (they override the caller's).
        var layoutFields = new Dictionary<string, string>(fields)
        {
            [CONTENT_FIELD] = htmlBody.Trim(),
            [SUBJECT_FIELD] = subject,
            [PREHEADER_FIELD] = preheader,
            [REASON_FIELD] = reason,
            [SITE_URL_FIELD] = _siteUrl
        };
        var htmlLayout = files.TryGetValue(LAYOUT_ID + HTML, out var hl) ? hl : "{{{content}}}";
        var html = Apply(LAYOUT_ID, htmlLayout, layoutFields, html: true);

        layoutFields[CONTENT_FIELD] = CollapseBlankLines(textBody).Trim();
        var textLayout = files.TryGetValue(LAYOUT_ID + TEXT, out var tl) ? tl : "{{{content}}}";
        var text = NormalizeText(Apply(LAYOUT_ID, textLayout, layoutFields, html: false));

        return new RenderedEmail { Subject = subject, Html = html, Text = text };
    }

    /// <summary>Removes the first match from <paramref name="html"/> and returns its decoded text (null when absent).</summary>
    private static string Extract(Regex pattern, ref string html)
    {
        var match = pattern.Match(html);
        if (!match.Success)
            return null;
        html = html.Remove(match.Index, match.Length);
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    private static string CollapseBlankLines(string text)
    {
        var unix = text.Replace("\r\n", "\n").Replace('\r', '\n');
        return Regex.Replace(unix, @"\n{3,}", "\n\n");
    }

    /// <summary>Templates of <paramref name="language"/>, or of <c>pt</c> when that language lacks this template.</summary>
    private IReadOnlyDictionary<string, string> ResolveLanguage(string templateId, string language)
    {
        var requested = (language ?? string.Empty).Trim().ToLowerInvariant();
        foreach (var candidate in new[] { requested, DEFAULT_LANGUAGE })
        {
            if (candidate.Length > 0
                && _templates.TryGetValue(candidate, out var files)
                && files.ContainsKey(templateId + HTML)
                && files.ContainsKey(templateId + TEXT))
                return files;
        }
        throw new EmailTemplateException($"Modelo de e-mail desconhecido: {templateId}.");
    }

    /// <summary>
    /// Sections first (only on the template text), then every variable in a single pass, so a value
    /// is never parsed again (a value with <c>{{</c> stays literal). Missing fields and leftover
    /// braces throw <see cref="EmailTemplateException"/>.
    /// </summary>
    private static string Apply(string templateId, string source, IReadOnlyDictionary<string, string> fields, bool html)
    {
        var missing = new SortedSet<string>(StringComparer.Ordinal);

        var expanded = source;
        // Innermost-last: a section keeps its inner sections, expanded in the next pass.
        for (var guard = 0; guard < 50 && SECTION.IsMatch(expanded); guard++)
        {
            expanded = SECTION.Replace(expanded, match =>
            {
                var name = match.Groups[2].Value;
                // A block field that was not sent counts as empty (not an error); the fields inside a
                // removed block are not required either (they are gone before the field pass).
                fields.TryGetValue(name, out var value);
                var filled = !string.IsNullOrWhiteSpace(value);
                var show = match.Groups[1].Value == "#" ? filled : !filled;
                return show ? match.Groups[3].Value : string.Empty;
            });
        }

        // Anything that is not a well-formed variable after the sections is a template error
        // (only "{{" is checked: "}}" is legal in CSS, e.g. nested media queries).
        var leftover = VARIABLE.Replace(expanded, string.Empty);
        if (leftover.Contains("{{"))
            throw new EmailTemplateException($"Modelo {templateId}: marcação {{{{…}}}} inválida ou seção não fechada.");

        var result = VARIABLE.Replace(expanded, match =>
        {
            var raw = match.Groups[1].Success;
            var name = raw ? match.Groups[1].Value : match.Groups[2].Value;
            if (!fields.TryGetValue(name, out var value))
            {
                missing.Add(name);
                return string.Empty;
            }
            value ??= string.Empty;
            if (raw || !html)
                return value;
            var encoded = HtmlText.Encode(value);
            return match.Groups[3].Success ? NewLinesToBr(encoded) : encoded;
        });

        if (missing.Count > 0)
            throw new EmailTemplateException($"Modelo {templateId}: campos ausentes: {string.Join(", ", missing)}.");
        return result;
    }

    private static string NewLinesToBr(string encoded) =>
        encoded.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", "<br>\n");

    /// <summary>Single line, trimmed, at most 998 characters (MailerSend limit).</summary>
    private static string NormalizeSubject(string subject)
    {
        var single = Regex.Replace(subject ?? string.Empty, @"\s+", " ").Trim();
        return single.Length > 998 ? single[..998] : single;
    }

    /// <summary>Unix line breaks and at most one blank line in a row (left by hidden sections).</summary>
    private static string NormalizeText(string text)
    {
        var unix = text.Replace("\r\n", "\n").Replace('\r', '\n');
        unix = Regex.Replace(unix, @"[ \t]+\n", "\n");
        unix = Regex.Replace(unix, @"\n{3,}", "\n\n");
        return unix.Trim() + "\n";
    }

    private static IReadOnlyDictionary<string, string> LoadEmbedded(Assembly assembly)
    {
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in assembly.GetManifestResourceNames())
        {
            var normalized = name.Replace('\\', '/');
            if (!normalized.StartsWith(RESOURCE_PREFIX, StringComparison.OrdinalIgnoreCase))
                continue;
            var extension = Path.GetExtension(normalized);
            if (!string.Equals(extension, HTML, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(extension, TEXT, StringComparison.OrdinalIgnoreCase))
                continue;

            using var stream = assembly.GetManifestResourceStream(name);
            if (stream == null)
                continue;
            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            files[normalized[RESOURCE_PREFIX.Length..]] = reader.ReadToEnd();
        }
        return files;
    }
}
