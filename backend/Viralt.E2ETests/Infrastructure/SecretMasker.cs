using System.Text.RegularExpressions;

namespace Viralt.E2ETests.Infrastructure;

/// <summary>
/// Masks key, card, CVV, document and password in every text that goes to the report or the console
/// (contracts/e2e-runner.md "Mascaramento"): known values are replaced by <c>***</c> (short ones such as the
/// CVV only as a whole word), and any other standalone 13–19 digit run that passes the Luhn check (a card
/// number) too. A digit run glued to letters, digits, '_' or '-' (e-mails, slugs, ids such as
/// <c>p1-20261215120252-67l4@…</c>) is part of a bigger token, not a card. Allowed values (the runId) are never masked.
/// </summary>
public sealed class SecretMasker
{
    public const string MASK = "***";
    private const int SHORT_SECRET_LENGTH = 6;
    private static readonly Regex CardLike = new(@"(?<![\p{L}\p{N}_\-])(?:\d[ .\-]?){12,18}\d(?![\p{L}\p{N}_])", RegexOptions.Compiled);
    private readonly List<string> _secrets = new();
    private readonly List<string> _allowed = new();

    public SecretMasker(IEnumerable<string>? secrets = null, IEnumerable<string>? allowed = null)
    {
        if (secrets != null) foreach (var s in secrets) Add(s);
        if (allowed != null) foreach (var a in allowed) Allow(a);
    }

    public void Add(string? secret)
    {
        if (string.IsNullOrWhiteSpace(secret) || secret.Length < 3) return;
        if (!_secrets.Contains(secret)) _secrets.Add(secret);
        // Longest first, so a value that contains another is masked whole.
        _secrets.Sort((a, b) => b.Length.CompareTo(a.Length));
    }

    /// <summary>A value that is not secret even if it looks like one (e.g. the runId timestamp).</summary>
    public void Allow(string? value)
    {
        if (!string.IsNullOrWhiteSpace(value)) _allowed.Add(value);
    }

    public string Mask(string? text)
    {
        if (string.IsNullOrEmpty(text)) return text ?? string.Empty;
        var result = text;
        foreach (var secret in _secrets)
        {
            result = secret.Length < SHORT_SECRET_LENGTH
                ? Regex.Replace(result, $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(secret)}(?![\p{{L}}\p{{N}}])", MASK)
                : result.Replace(secret, MASK, StringComparison.Ordinal);
        }
        return CardLike.Replace(result, match =>
        {
            var digits = new string(match.Value.Where(char.IsDigit).ToArray());
            if (_allowed.Any(a => a.Contains(match.Value, StringComparison.Ordinal) || a.Contains(digits, StringComparison.Ordinal)))
                return match.Value;
            return PassesLuhn(digits) ? MASK : match.Value;
        });
    }

    private static bool PassesLuhn(string digits)
    {
        var sum = 0;
        var doubleIt = false;
        for (var i = digits.Length - 1; i >= 0; i--)
        {
            var d = digits[i] - '0';
            if (doubleIt) { d *= 2; if (d > 9) d -= 9; }
            sum += d;
            doubleIt = !doubleIt;
        }
        return sum % 10 == 0;
    }
}
