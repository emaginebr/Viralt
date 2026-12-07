namespace Viralt.Domain.Utils;

/// <summary>Languages of the e-mails (feature 010): <c>pt</c> (default), <c>en</c> and <c>es</c>.</summary>
public static class EmailLanguage
{
    public const string DEFAULT = "pt";

    public static readonly IReadOnlySet<string> SUPPORTED = new HashSet<string> { "pt", "en", "es" };

    /// <summary><c>pt-BR</c> → <c>pt</c>, <c>EN</c> → <c>en</c>; unsupported or blank → null.</summary>
    public static string NormalizeOrNull(string language)
    {
        if (string.IsNullOrWhiteSpace(language))
            return null;
        var code = language.Trim().ToLowerInvariant();
        var dash = code.IndexOfAny(new[] { '-', '_' });
        if (dash > 0)
            code = code[..dash];
        return SUPPORTED.Contains(code) ? code : null;
    }

    /// <summary>First supported language among the candidates (participant, then campaign), else <c>pt</c>.</summary>
    public static string Resolve(params string[] candidates)
    {
        foreach (var candidate in candidates)
        {
            var normalized = NormalizeOrNull(candidate);
            if (normalized != null)
                return normalized;
        }
        return DEFAULT;
    }
}
