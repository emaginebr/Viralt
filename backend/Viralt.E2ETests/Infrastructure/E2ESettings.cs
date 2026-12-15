namespace Viralt.E2ETests.Infrastructure;

/// <summary>
/// Settings of the E2E run, read from <c>E2E__*</c> environment variables (contracts/e2e-runner.md).
/// The test key only comes from the environment. The card and holder default to the provider's public
/// Sandbox test data (the run refuses any target whose payments are not Sandbox, see EnvironmentGuard),
/// so only <c>E2E__BaseUrl</c> and <c>E2E__TestKey</c> are required; <c>E2E__Card*</c> override them.
/// </summary>
public sealed class E2ESettings
{
    public const string BASE_URL_VARIABLE = "E2E__BaseUrl";
    public const string DEFAULT_EMAIL_DOMAIN = "e2e.viralt.test";
    public const int DEFAULT_ACTION_DELAY_MS = 2500;
    public const int DEFAULT_PARTICIPANTS = 15;
    public const string DEFAULT_CARD_NUMBER = "5162306219378829";
    public const string DEFAULT_CARD_EXPIRY = "05/2030";
    public const string DEFAULT_CARD_CVV = "318";
    public const string DEFAULT_CARD_HOLDER = "E2E Teste";
    public const string DEFAULT_HOLDER_DOCUMENT = "24971563792";

    public string BaseUrl { get; init; } = string.Empty;
    public string ApiUrl { get; init; } = string.Empty;
    public string TestKey { get; init; } = string.Empty;
    public string EmailDomain { get; init; } = DEFAULT_EMAIL_DOMAIN;
    public string CardNumber { get; init; } = string.Empty;
    /// <summary>MM/AAAA (contract); the card form keeps only MMYY, see <see cref="CardExpiryMmYy"/>.</summary>
    public string CardExpiry { get; init; } = string.Empty;
    public string CardCvv { get; init; } = string.Empty;
    public string CardHolder { get; init; } = string.Empty;
    public string HolderDocument { get; init; } = string.Empty;
    public bool Headless { get; init; } = true;
    public int ActionDelayMs { get; init; } = DEFAULT_ACTION_DELAY_MS;
    public int Participants { get; init; } = DEFAULT_PARTICIPANTS;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(BaseUrl);

    public static E2ESettings FromEnvironment() => FromLookup(Environment.GetEnvironmentVariable);

    /// <summary>Builds the settings from any lookup (unit tests pass a dictionary).</summary>
    public static E2ESettings FromLookup(Func<string, string?> lookup)
    {
        string Get(string name) => (lookup($"E2E__{name}") ?? string.Empty).Trim();
        string GetOr(string name, string fallback) => Get(name) is { Length: > 0 } value ? value : fallback;

        var baseUrl = Get("BaseUrl").TrimEnd('/');
        var apiUrl = Get("ApiUrl").TrimEnd('/');
        return new E2ESettings
        {
            BaseUrl = baseUrl,
            ApiUrl = string.IsNullOrEmpty(apiUrl) ? baseUrl : apiUrl,
            TestKey = Get("TestKey"),
            EmailDomain = string.IsNullOrEmpty(Get("EmailDomain")) ? DEFAULT_EMAIL_DOMAIN : Get("EmailDomain"),
            CardNumber = GetOr("CardNumber", DEFAULT_CARD_NUMBER),
            CardExpiry = GetOr("CardExpiry", DEFAULT_CARD_EXPIRY),
            CardCvv = GetOr("CardCvv", DEFAULT_CARD_CVV),
            CardHolder = GetOr("CardHolder", DEFAULT_CARD_HOLDER),
            HolderDocument = GetOr("HolderDocument", DEFAULT_HOLDER_DOCUMENT),
            Headless = !bool.TryParse(Get("Headless"), out var headless) || headless,
            ActionDelayMs = int.TryParse(Get("ActionDelayMs"), out var delay) && delay >= 0 ? delay : DEFAULT_ACTION_DELAY_MS,
            Participants = int.TryParse(Get("Participants"), out var count) && count >= 2 ? count : DEFAULT_PARTICIPANTS,
        };
    }

    /// <summary>Required variables that are missing (the flow fails before creating anything).</summary>
    public IReadOnlyList<string> MissingRequired()
    {
        var missing = new List<string>();
        void Check(string value, string name) { if (string.IsNullOrWhiteSpace(value)) missing.Add($"E2E__{name}"); }
        Check(BaseUrl, "BaseUrl");
        Check(TestKey, "TestKey");
        return missing;
    }

    /// <summary>"MM/AAAA", "MM/AA", "MMAAAA" or "MMAA" → "MMAA" (the card input keeps 4 digits).</summary>
    public string CardExpiryMmYy
    {
        get
        {
            var digits = new string(CardExpiry.Where(char.IsDigit).ToArray());
            if (digits.Length == 6) return digits[..2] + digits[4..];
            return digits.Length >= 4 ? digits[..4] : digits;
        }
    }

    /// <summary>Values that must never reach the report or the console.</summary>
    public IEnumerable<string> Secrets() =>
        new[] { TestKey, CardNumber, CardCvv, HolderDocument, CardExpiry, CardExpiryMmYy }
            .Where(s => !string.IsNullOrWhiteSpace(s));
}
