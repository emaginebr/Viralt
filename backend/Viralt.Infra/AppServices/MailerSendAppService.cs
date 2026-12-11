using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using Viralt.DTO.MailerSend;
using Viralt.DTO.Settings;
using Viralt.Infra.Interfaces.AppServices;

namespace Viralt.Infra.AppServices;

/// <summary>
/// Sends transactional e-mail directly through the MailerSend REST API v1 (skill dotnet-mailersend).
/// Never returns "false" silently: every failure is a <see cref="MailerSendException"/> (missing
/// token, 401/403/422/429, 5xx, timeout, every recipient suppressed). The token and the e-mail body
/// are never logged; only the message id.
/// </summary>
public class MailerSendAppService : IMailerSendAppService
{
    public const string HttpClientName = "MailerSend";
    /// <summary>MailerSend accepts at most 5 tags, each up to 191 characters.</summary>
    public const int MAX_TAGS = 5;
    public const int MAX_TAG_LENGTH = 191;

    private static readonly JsonSerializerSettings SerializerSettings = new()
    {
        NullValueHandling = NullValueHandling.Ignore
    };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly MailerSendSetting _setting;
    private readonly ILogger<MailerSendAppService> _logger;

    public MailerSendAppService(IHttpClientFactory httpClientFactory, IOptions<MailerSendSetting> options,
        ILogger<MailerSendAppService> logger = null)
    {
        _httpClientFactory = httpClientFactory;
        _setting = options.Value;
        _logger = logger ?? NullLogger<MailerSendAppService>.Instance;
    }

    public async Task<MailerSendResult> SendMail(MailerInfo email)
    {
        if (email == null)
            throw new ArgumentNullException(nameof(email));

        if (string.IsNullOrWhiteSpace(_setting.ApiToken))
            throw new MailerSendException("MailerSend__ApiToken não configurado");

        email.From ??= new MailerRecipientInfo();
        // A caller that sets only the display name (feature 014: "{brand} via Viralt") keeps the
        // configured, verified sender address.
        if (string.IsNullOrWhiteSpace(email.From.Email))
            email.From.Email = _setting.FromEmail;
        if (string.IsNullOrWhiteSpace(email.From.Name))
            email.From.Name = _setting.FromName;
        if (email.ReplyTo != null && string.IsNullOrWhiteSpace(email.ReplyTo.Email))
            email.ReplyTo = null;
        email.Tags = NormalizeTags(email.Tags);

        var client = _httpClientFactory.CreateClient(HttpClientName);
        var json = JsonConvert.SerializeObject(email, SerializerSettings);

        using var request = new HttpRequestMessage(HttpMethod.Post, "email")
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        // Token per request: never change DefaultRequestHeaders of a shared HttpClient.
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _setting.ApiToken.Trim());
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new MailerSendException($"MailerSend indisponível: {ex.Message}", inner: ex);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
                throw await BuildExceptionAsync(response);

            var result = new MailerSendResult
            {
                MessageId = response.Headers.TryGetValues("x-message-id", out var ids) ? ids.FirstOrDefault() : null,
                Paused = response.Headers.TryGetValues("x-send-paused", out var paused)
                         && string.Equals(paused.FirstOrDefault(), "true", StringComparison.OrdinalIgnoreCase),
                QuotaRemaining = ReadIntHeader(response, "x-apiquota-remaining")
            };

            // 202 with JSON = suppression warnings (SOME_SUPPRESSED / ALL_SUPPRESSED).
            var body = response.Content == null ? null : await response.Content.ReadAsStringAsync();
            var warning = TryDeserialize<MailerWarningResponse>(body);
            if (warning?.Warnings != null)
            {
                result.AllSuppressed = warning.Warnings.Any(w => w?.Type == "ALL_SUPPRESSED");
                result.SuppressedRecipients = warning.Warnings
                    .Where(w => w?.Recipients != null)
                    .SelectMany(w => w.Recipients)
                    .Where(r => !string.IsNullOrWhiteSpace(r?.Email))
                    .Select(r => r.Email)
                    .Distinct()
                    .ToList();
                if (result.SuppressedRecipients.Count > 0)
                    _logger.LogWarning("MailerSend suprimiu {Count} destinatário(s) da mensagem {MessageId}",
                        result.SuppressedRecipients.Count, result.MessageId);
            }

            if (result.AllSuppressed)
                throw new MailerSendException(
                    "MailerSend: nenhum destinatário recebeu o e-mail (todos suprimidos por bounce, bloqueio ou reclamação).",
                    response.StatusCode);

            _logger.LogInformation("MailerSend aceitou a mensagem {MessageId} (pausada: {Paused}, cota restante: {Quota})",
                result.MessageId, result.Paused, result.QuotaRemaining);
            return result;
        }
    }

    private static List<string> NormalizeTags(IList<string> tags)
    {
        var normalized = (tags ?? new List<string>())
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Select(t => t.Trim())
            .Select(t => t.Length > MAX_TAG_LENGTH ? t[..MAX_TAG_LENGTH] : t)
            .Distinct()
            .Take(MAX_TAGS)
            .ToList();
        return normalized.Count == 0 ? null : normalized;
    }

    private static async Task<MailerSendException> BuildExceptionAsync(HttpResponseMessage response)
    {
        var status = response.StatusCode;
        var body = response.Content == null ? null : await response.Content.ReadAsStringAsync();
        var error = TryDeserialize<MailerErrorInfo>(body);

        return (int)status switch
        {
            401 or 403 => new MailerSendException(
                $"MailerSend: token inválido ou sem permissão (MailerSend__ApiToken){FormatDetail(error?.Message)}", status),
            422 => new MailerSendException(
                $"MailerSend: {BuildValidationMessage(error)}", status,
                errors: error?.Errors?.ToDictionary(kv => kv.Key, kv => kv.Value ?? new List<string>())),
            // #MS42903 = per-minute rate limit (retry-after); #MS42901 = daily quota (only after 00:00 UTC).
            429 => new MailerSendException(
                $"MailerSend: {(error?.Message?.Contains("MS42901") == true ? "cota diária da API esgotada" : "limite de requisições por minuto atingido")}{FormatDetail(error?.Message)}",
                status,
                retryAfterSeconds: response.Headers.RetryAfter?.Delta is { } delta
                    ? (int)delta.TotalSeconds
                    : ReadIntHeader(response, "retry-after")),
            _ => new MailerSendException($"MailerSend: HTTP {(int)status}{FormatDetail(error?.Message)}", status)
        };
    }

    private static string FormatDetail(string message) =>
        string.IsNullOrWhiteSpace(message) ? string.Empty : $" ({message})";

    private static string BuildValidationMessage(MailerErrorInfo error)
    {
        if (error == null || string.IsNullOrWhiteSpace(error.Message))
            return "dados inválidos.";

        var details = error.Errors?
            .SelectMany(kv => (kv.Value ?? new List<string>()).Select(v => $"{kv.Key}: {v}"))
            .ToList();

        return details == null || details.Count == 0
            ? error.Message
            : $"{error.Message} ({string.Join("; ", details)})";
    }

    private static T TryDeserialize<T>(string body) where T : class
    {
        if (string.IsNullOrWhiteSpace(body))
            return null;
        try
        {
            return JsonConvert.DeserializeObject<T>(body);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static int? ReadIntHeader(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) && int.TryParse(values.FirstOrDefault(), out var value)
            ? value
            : null;
}
