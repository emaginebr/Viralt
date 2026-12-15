using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Viralt.E2ETests.Pages;

/// <summary>Shared helpers of the page objects (pt UI, absolute URLs, JSON answers of the API).</summary>
public abstract class PageBase
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(30);

    protected PageBase(IPage page, string baseUrl)
    {
        Page = page;
        BaseUrl = baseUrl.TrimEnd('/');
    }

    public IPage Page { get; }
    protected string BaseUrl { get; }

    protected string Url(string path) => $"{BaseUrl}/{path.TrimStart('/')}";

    protected Task GotoAsync(string path) =>
        Page.GotoAsync(Url(path), new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded });

    protected static float Ms(TimeSpan span) => (float)span.TotalMilliseconds;

    /// <summary>Regex anchored at the start, for buttons whose name has an extra sr-only part.</summary>
    protected static Regex StartsWith(string text) => new($"^\\s*{Regex.Escape(text)}", RegexOptions.IgnoreCase);

    /// <summary>Waits for an API answer whose path contains <paramref name="pathFragment"/>, triggered by <paramref name="action"/>.</summary>
    protected async Task<JsonElement> RunAndReadJsonAsync(string pathFragment, Func<Task> action, string method = "POST", TimeSpan? timeout = null)
    {
        var response = await Page.RunAndWaitForResponseAsync(action,
            r => r.Url.Contains(pathFragment, StringComparison.OrdinalIgnoreCase)
                 && string.Equals(r.Request.Method, method, StringComparison.OrdinalIgnoreCase),
            new PageRunAndWaitForResponseOptions { Timeout = Ms(timeout ?? DefaultTimeout) });
        var body = await response.TextAsync();
        if (!response.Ok)
            throw new InvalidOperationException($"{method} {pathFragment} → HTTP {response.Status}: {Truncate(body)}");
        using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
        return doc.RootElement.Clone();
    }

    /// <summary>Throws when an answer carries <c>sucesso: false</c>.</summary>
    protected static void EnsureSuccess(JsonElement json, string what)
    {
        if (json.ValueKind == JsonValueKind.Object
            && json.TryGetProperty("sucesso", out var ok) && ok.ValueKind == JsonValueKind.False)
        {
            var message = json.TryGetProperty("mensagem", out var m) ? m.ToString() : string.Empty;
            var code = json.TryGetProperty("code", out var c) ? c.ToString() : string.Empty;
            throw new InvalidOperationException($"{what} recusado: {code} {message}".Trim());
        }
    }

    /// <summary>First property named <paramref name="name"/> anywhere in the JSON (case-insensitive).</summary>
    public static JsonElement? FindProperty(JsonElement element, string name)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                    if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)
                        && property.Value.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined))
                        return property.Value;
                foreach (var property in element.EnumerateObject())
                {
                    var found = FindProperty(property.Value, name);
                    if (found.HasValue) return found;
                }
                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    var found = FindProperty(item, name);
                    if (found.HasValue) return found;
                }
                break;
        }
        return null;
    }

    protected static string Truncate(string text, int max = 300) => text.Length > max ? text[..max] + "…" : text;
}
