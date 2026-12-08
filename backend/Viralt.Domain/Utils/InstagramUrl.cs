using System.Text.RegularExpressions;

namespace Viralt.Domain.Utils;

/// <summary>
/// Normalization and validation of Instagram profiles, posts, usernames and hashtags (feature 011,
/// research R4). The backend is the source of truth (the frontend mirror in
/// <c>Services/instagram.ts</c> only gives early feedback). No call to Instagram is ever made.
/// <list type="bullet">
/// <item>username: 1–30 characters of <c>[a-z0-9._]</c> (case-insensitive, stored lower-case), no
/// dot at the start or at the end and no <c>..</c>; reserved paths (<c>p</c>, <c>reel</c>…) refused;</item>
/// <item>hosts: <c>instagram.com</c>, <c>www.instagram.com</c>, <c>m.instagram.com</c>;</item>
/// <item>querystring and fragment are always discarded.</item>
/// </list>
/// </summary>
public static class InstagramUrl
{
    public const int USERNAME_MAX_LENGTH = 30;
    public const int POST_ID_MIN_LENGTH = 5;
    public const int POST_ID_MAX_LENGTH = 64;
    /// <summary>Maximum length of the hashtags / keyword text (<c>entry_label</c>).</summary>
    public const int HASHTAGS_MAX_LENGTH = 100;

    public const string BASE_URL = "https://www.instagram.com/";

    private static readonly HashSet<string> HOSTS = new(StringComparer.OrdinalIgnoreCase)
    {
        "instagram.com",
        "www.instagram.com",
        "m.instagram.com"
    };

    /// <summary>First path segments that are not profiles.</summary>
    private static readonly HashSet<string> RESERVED = new(StringComparer.OrdinalIgnoreCase)
    {
        "p", "reel", "reels", "explore", "stories", "accounts", "direct", "tv"
    };

    private static readonly Regex USERNAME_PATTERN =
        new("^[a-z0-9._]{1,30}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex POST_ID_PATTERN =
        new("^[A-Za-z0-9_-]{5,64}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex HASHTAG_PATTERN =
        new(@"^#[\p{L}\p{N}_]{1,100}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex WHITESPACE = new(@"\s+", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>
    /// Profile handle (<c>@ana</c>, <c>ana</c> or a profile link) as the bare lower-case
    /// username, without "@" (<c>ana</c>). False for blank, invalid or reserved values.
    /// </summary>
    public static bool TryNormalizeHandle(string input, out string handle)
    {
        handle = null;
        var value = input?.Trim();
        if (string.IsNullOrEmpty(value))
            return false;

        string candidate;
        if (LooksLikeUrl(value))
        {
            if (!TryParseInstagramUri(value, out var uri))
                return false;
            var segments = Segments(uri);
            if (segments.Length != 1)
                return false;
            candidate = segments[0];
        }
        else
        {
            candidate = value.StartsWith('@') ? value[1..] : value;
        }

        candidate = candidate.ToLowerInvariant();
        if (!IsValidUsername(candidate))
            return false;

        handle = candidate;
        return true;
    }

    /// <summary>
    /// Profile (<c>@marca</c>, <c>marca</c> or <c>http(s)://(www.|m.)instagram.com/marca[/][?…]</c>)
    /// as <c>https://www.instagram.com/marca/</c>.
    /// </summary>
    public static bool TryNormalizeProfile(string input, out string profileUrl)
    {
        profileUrl = null;
        if (!TryNormalizeHandle(input, out var handle))
            return false;
        profileUrl = ProfileUrl(handle);
        return true;
    }

    /// <summary>
    /// Post or reel (<c>instagram.com/p/{id}</c>, <c>/reel/{id}</c> or <c>/{usuario}/p/{id}</c>) as
    /// <c>https://www.instagram.com/p/{id}/</c> or <c>https://www.instagram.com/reel/{id}/</c>.
    /// The id keeps its case (Instagram ids are case-sensitive).
    /// </summary>
    public static bool TryNormalizePost(string input, out string postUrl)
    {
        postUrl = null;
        var value = input?.Trim();
        if (string.IsNullOrEmpty(value) || !TryParseInstagramUri(value, out var uri))
            return false;

        var segments = Segments(uri);
        string kind, id;
        if (segments.Length == 2)
        {
            kind = segments[0];
            id = segments[1];
        }
        else if (segments.Length == 3 && IsValidUsername(segments[0].ToLowerInvariant()))
        {
            kind = segments[1];
            id = segments[2];
        }
        else
        {
            return false;
        }

        kind = kind.ToLowerInvariant();
        if ((kind != "p" && kind != "reel") || !POST_ID_PATTERN.IsMatch(id))
            return false;

        postUrl = $"{BASE_URL}{kind}/{id}/";
        return true;
    }

    /// <summary><c>https://www.instagram.com/{handle}/</c>.</summary>
    public static string ProfileUrl(string handle) => $"{BASE_URL}{handle}/";

    /// <summary>1–30 characters of <c>[a-z0-9._]</c>, no dot at the start or at the end, no <c>..</c>, not reserved.</summary>
    public static bool IsValidUsername(string username) =>
        !string.IsNullOrEmpty(username)
        && username.Length <= USERNAME_MAX_LENGTH
        && USERNAME_PATTERN.IsMatch(username)
        && !username.StartsWith('.')
        && !username.EndsWith('.')
        && !username.Contains("..")
        && !RESERVED.Contains(username);

    /// <summary>Hashtags separated by single spaces, trimmed (<c>"  #marca   #promo "</c> → <c>"#marca #promo"</c>).</summary>
    public static string NormalizeHashtags(string input) =>
        string.IsNullOrWhiteSpace(input) ? null : WHITESPACE.Replace(input.Trim(), " ");

    /// <summary>
    /// Every token is <c>#[\p{L}\p{N}_]{1,100}</c> and the whole text has up to
    /// <see cref="HASHTAGS_MAX_LENGTH"/> characters (after <see cref="NormalizeHashtags"/>).
    /// </summary>
    public static bool AreValidHashtags(string input)
    {
        var normalized = NormalizeHashtags(input);
        return normalized != null
               && normalized.Length <= HASHTAGS_MAX_LENGTH
               && normalized.Split(' ').All(tag => HASHTAG_PATTERN.IsMatch(tag));
    }

    private static bool LooksLikeUrl(string value) =>
        value.Contains('/') || value.Contains("instagram.com", StringComparison.OrdinalIgnoreCase);

    /// <summary>http(s) (or scheme-less) URL on an Instagram host.</summary>
    private static bool TryParseInstagramUri(string value, out Uri uri)
    {
        uri = null;
        var candidate = value.Contains("://", StringComparison.Ordinal) ? value : "https://" + value;
        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var parsed))
            return false;
        if (parsed.Scheme != Uri.UriSchemeHttps && parsed.Scheme != Uri.UriSchemeHttp)
            return false;
        if (!HOSTS.Contains(parsed.Host) || !string.IsNullOrEmpty(parsed.UserInfo) || !parsed.IsDefaultPort)
            return false;
        uri = parsed;
        return true;
    }

    /// <summary>Non-empty path segments (querystring and fragment are not part of the path).</summary>
    private static string[] Segments(Uri uri) =>
        uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
}
