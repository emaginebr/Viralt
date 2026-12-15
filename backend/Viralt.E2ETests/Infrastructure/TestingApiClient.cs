using System.Net.Http.Json;

namespace Viralt.E2ETests.Infrastructure;

/// <summary>
/// <c>POST api/testing/confirm-email</c> (contracts/api-environment-testing.md): confirms the e-mail of a test
/// account (domain <c>Testing:EmailDomain</c>) with the header <c>X-Viralt-Test-Key</c>. Exists only outside
/// production; the key is never logged.
/// </summary>
public sealed class TestingApiClient
{
    public const string TEST_KEY_HEADER = "X-Viralt-Test-Key";
    private readonly HttpClient _http;
    private readonly string _apiUrl;
    private readonly string _testKey;

    public TestingApiClient(HttpClient http, string apiUrl, string testKey)
    {
        _http = http;
        _apiUrl = apiUrl.TrimEnd('/');
        _testKey = testKey;
    }

    public async Task ConfirmEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{_apiUrl}/api/testing/confirm-email")
        {
            Content = JsonContent.Create(new { email }),
        };
        request.Headers.Add(TEST_KEY_HEADER, _testKey);
        using var response = await _http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new InvalidOperationException(
                $"POST api/testing/confirm-email → HTTP {(int)response.StatusCode}{(body.Length > 0 ? ": " + body[..Math.Min(body.Length, 200)] : "")}");
        }
    }
}
