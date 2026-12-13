using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Viralt.DTO.Asaas;
using Viralt.DTO.Settings;
using Viralt.Infra.Interfaces.AppServices;

namespace Viralt.Infra.AppServices;

/// <summary>
/// HTTP adapter of the payment provider REST API v3 (skill <c>dotnet-asaas</c>, feature 017). Uses the
/// named client <see cref="HTTP_CLIENT_NAME"/> (base URL of the environment, timeout, User-Agent); the
/// key goes per request in the <c>access_token</c> header. Logs only ids, status and HTTP codes: never the
/// key, bodies, card data nor personal data.
/// </summary>
public class AsaasAppService : IAsaasAppService
{
    public const string HTTP_CLIENT_NAME = "Asaas";

    /// <summary>Client without the key, used only to download the boleto PDF (another host).</summary>
    public const string FILES_HTTP_CLIENT_NAME = "AsaasFiles";

    public const string ACCESS_TOKEN_HEADER = "access_token";

    /// <summary>Hosts accepted for the boleto PDF download (protects against SSRF).</summary>
    private static readonly string[] PDF_HOST_SUFFIXES = { "asaas.com" };

    private const int MAX_PDF_BYTES = 5 * 1024 * 1024;

    private static readonly JsonSerializerOptions JSON_OPTIONS = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly AsaasSettings _settings;
    private readonly ILogger<AsaasAppService> _logger;

    public AsaasAppService(IHttpClientFactory httpClientFactory, IOptions<AsaasSettings> settings,
        ILogger<AsaasAppService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _settings = settings.Value;
        _logger = logger;
    }

    public bool IsConfigured => _settings.IsConfigured;

    #region Customers

    public Task<AsaasCustomerInfo> CreateCustomerAsync(AsaasCustomerRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.CpfCnpj = OnlyDigits(request.CpfCnpj);
        return SendAsync<AsaasCustomerInfo>(HttpMethod.Post, "customers", request, cancellationToken);
    }

    public async Task<AsaasCustomerInfo> FindCustomerByCpfCnpjAsync(string cpfCnpj, CancellationToken cancellationToken = default)
    {
        var digits = OnlyDigits(cpfCnpj);
        if (digits.Length == 0)
            return null;
        var list = await SendAsync<AsaasListResponse<AsaasCustomerInfo>>(HttpMethod.Get,
            $"customers?cpfCnpj={Uri.EscapeDataString(digits)}", null, cancellationToken);
        return list?.Data?.FirstOrDefault(c => !c.Deleted);
    }

    public async Task<AsaasCustomerInfo> GetCustomerAsync(string customerId, CancellationToken cancellationToken = default)
    {
        try
        {
            return await SendAsync<AsaasCustomerInfo>(HttpMethod.Get, $"customers/{Escape(customerId)}", null, cancellationToken);
        }
        catch (AsaasException ex) when (ex.IsNotFound)
        {
            return null;
        }
    }

    #endregion

    #region Payments

    public async Task<AsaasPaymentInfo> CreatePaymentAsync(AsaasPaymentRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var payment = await SendAsync<AsaasPaymentInfo>(HttpMethod.Post, "payments", request, cancellationToken);
        _logger.LogInformation("Payment provider: charge {PaymentId} created ({BillingType}, {Status}).",
            payment?.Id, payment?.BillingType, payment?.Status);
        return payment;
    }

    public async Task<AsaasPaymentInfo> GetPaymentAsync(string paymentId, CancellationToken cancellationToken = default)
    {
        try
        {
            return await SendAsync<AsaasPaymentInfo>(HttpMethod.Get, $"payments/{Escape(paymentId)}", null, cancellationToken);
        }
        catch (AsaasException ex) when (ex.IsNotFound)
        {
            return null;
        }
    }

    public Task<AsaasPixQrCodeInfo> GetPixQrCodeAsync(string paymentId, CancellationToken cancellationToken = default) =>
        SendAsync<AsaasPixQrCodeInfo>(HttpMethod.Get, $"payments/{Escape(paymentId)}/pixQrCode", null, cancellationToken);

    public Task<AsaasBoletoInfo> GetBoletoAsync(string paymentId, CancellationToken cancellationToken = default) =>
        SendAsync<AsaasBoletoInfo>(HttpMethod.Get, $"payments/{Escape(paymentId)}/identificationField", null, cancellationToken);

    public async Task<byte[]> DownloadBoletoPdfAsync(string paymentId, CancellationToken cancellationToken = default)
    {
        var payment = await GetPaymentAsync(paymentId, cancellationToken);
        if (payment == null || string.IsNullOrWhiteSpace(payment.BankSlipUrl))
            return null;
        if (!Uri.TryCreate(payment.BankSlipUrl, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !PDF_HOST_SUFFIXES.Any(s => uri.Host.Equals(s, StringComparison.OrdinalIgnoreCase)
                                          || uri.Host.EndsWith("." + s, StringComparison.OrdinalIgnoreCase)))
        {
            _logger.LogWarning("Payment provider: boleto PDF address of {PaymentId} refused (unexpected host).", paymentId);
            return null;
        }

        var client = _httpClientFactory.CreateClient(FILES_HTTP_CLIENT_NAME);
        try
        {
            using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode)
                throw new AsaasException($"Payment provider: boleto PDF HTTP {(int)response.StatusCode}.", response.StatusCode);
            if (response.Content.Headers.ContentLength is > MAX_PDF_BYTES)
                throw new AsaasException("Payment provider: boleto PDF too large.");
            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            return bytes.Length > MAX_PDF_BYTES ? throw new AsaasException("Payment provider: boleto PDF too large.") : bytes;
        }
        catch (HttpRequestException ex)
        {
            throw new AsaasException("Payment provider: boleto PDF unreachable.", null, null, ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AsaasException("Payment provider: boleto PDF timeout.", null, null, ex);
        }
    }

    public Task<AsaasPaymentInfo> RefundPaymentAsync(string paymentId, AsaasRefundRequest request = null, CancellationToken cancellationToken = default) =>
        SendAsync<AsaasPaymentInfo>(HttpMethod.Post, $"payments/{Escape(paymentId)}/refund", request ?? new AsaasRefundRequest(), cancellationToken);

    public async Task DeletePaymentAsync(string paymentId, CancellationToken cancellationToken = default)
    {
        try
        {
            await SendAsync<JsonElement>(HttpMethod.Delete, $"payments/{Escape(paymentId)}", null, cancellationToken);
        }
        catch (AsaasException ex) when (ex.IsNotFound)
        {
            // Already gone: nothing to delete.
        }
    }

    #endregion

    #region Card

    public Task<AsaasCreditCardResult> TokenizeCreditCardAsync(AsaasTokenizeCardRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return SendAsync<AsaasCreditCardResult>(HttpMethod.Post, "creditCard/tokenizeCreditCard", request, cancellationToken);
    }

    #endregion

    #region Subscriptions

    public async Task<AsaasSubscriptionInfo> CreateSubscriptionAsync(AsaasSubscriptionRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var subscription = await SendAsync<AsaasSubscriptionInfo>(HttpMethod.Post, "subscriptions", request, cancellationToken);
        _logger.LogInformation("Payment provider: subscription {SubscriptionId} created ({BillingType}).",
            subscription?.Id, request.BillingType);
        return subscription;
    }

    public async Task<AsaasSubscriptionInfo> GetSubscriptionAsync(string subscriptionId, CancellationToken cancellationToken = default)
    {
        try
        {
            return await SendAsync<AsaasSubscriptionInfo>(HttpMethod.Get, $"subscriptions/{Escape(subscriptionId)}", null, cancellationToken);
        }
        catch (AsaasException ex) when (ex.IsNotFound)
        {
            return null;
        }
    }

    public Task<AsaasSubscriptionInfo> UpdateSubscriptionAsync(string subscriptionId, AsaasSubscriptionUpdateRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return SendAsync<AsaasSubscriptionInfo>(HttpMethod.Put, $"subscriptions/{Escape(subscriptionId)}", request, cancellationToken);
    }

    public Task<AsaasSubscriptionInfo> UpdateSubscriptionCreditCardAsync(string subscriptionId, AsaasSubscriptionCardRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return SendAsync<AsaasSubscriptionInfo>(HttpMethod.Put, $"subscriptions/{Escape(subscriptionId)}/creditCard", request, cancellationToken);
    }

    public async Task DeleteSubscriptionAsync(string subscriptionId, CancellationToken cancellationToken = default)
    {
        try
        {
            await SendAsync<JsonElement>(HttpMethod.Delete, $"subscriptions/{Escape(subscriptionId)}", null, cancellationToken);
        }
        catch (AsaasException ex) when (ex.IsNotFound)
        {
            // Already gone: nothing to delete.
        }
    }

    public async Task<List<AsaasPaymentInfo>> ListSubscriptionPaymentsAsync(string subscriptionId, CancellationToken cancellationToken = default)
    {
        var list = await SendAsync<AsaasListResponse<AsaasPaymentInfo>>(HttpMethod.Get,
            $"subscriptions/{Escape(subscriptionId)}/payments?limit=100", null, cancellationToken);
        return list?.Data ?? new List<AsaasPaymentInfo>();
    }

    #endregion

    private async Task<T> SendAsync<T>(HttpMethod method, string path, object payload, CancellationToken cancellationToken)
    {
        if (!_settings.IsConfigured)
            throw new AsaasException("Payment provider: API key not configured.");

        var client = _httpClientFactory.CreateClient(HTTP_CLIENT_NAME);
        using var request = new HttpRequestMessage(method, path);
        request.Headers.TryAddWithoutValidation(ACCESS_TOKEN_HEADER, _settings.ApiKey);
        if (payload != null)
            request.Content = JsonContent.Create(payload, payload.GetType(), options: JSON_OPTIONS);

        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning("Payment provider: {Method} {Resource} unreachable.", method.Method, ResourceOf(path));
            throw new AsaasException("Payment provider: unreachable.", null, null, ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("Payment provider: {Method} {Resource} timeout.", method.Method, ResourceOf(path));
            throw new AsaasException("Payment provider: timeout.", null, null, ex);
        }

        using (response)
        {
            if (response.IsSuccessStatusCode)
            {
                if (typeof(T) == typeof(JsonElement) || response.Content.Headers.ContentLength == 0)
                    return default;
                return await response.Content.ReadFromJsonAsync<T>(JSON_OPTIONS, cancellationToken);
            }

            AsaasErrorResponse error = null;
            try
            {
                error = await response.Content.ReadFromJsonAsync<AsaasErrorResponse>(JSON_OPTIONS, cancellationToken);
            }
            catch (Exception)
            {
                // Body is not the provider error JSON: keep only the status.
            }

            var codes = error?.Errors?.Select(e => e.Code).Where(c => !string.IsNullOrWhiteSpace(c)).ToList()
                        ?? new List<string>();
            var status = response.StatusCode;
            // Error codes are logged (they are not personal data); descriptions may echo input and are not.
            _logger.LogWarning("Payment provider: {Method} {Resource} answered HTTP {Status} ({Codes}).",
                method.Method, ResourceOf(path), (int)status, string.Join(",", codes));

            throw status switch
            {
                HttpStatusCode.Unauthorized => new AsaasException("Payment provider: invalid API key (401).", status, codes),
                HttpStatusCode.Forbidden => new AsaasException("Payment provider: access denied (403).", status, codes),
                HttpStatusCode.NotFound => new AsaasException("Payment provider: resource not found (404).", status, codes),
                (HttpStatusCode)429 => new AsaasException("Payment provider: rate limit (429).", status, codes),
                HttpStatusCode.BadRequest => new AsaasException("Payment provider: invalid data (400).", status, codes),
                _ => new AsaasException($"Payment provider: HTTP {(int)status}.", status, codes)
            };
        }
    }

    /// <summary>First segment of the path (e.g. <c>payments</c>): logs never carry ids with query strings.</summary>
    private static string ResourceOf(string path)
    {
        var clean = path.Split('?')[0];
        var slash = clean.IndexOf('/');
        return slash < 0 ? clean : clean[..slash];
    }

    private static string Escape(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new AsaasException("Payment provider: empty id.");
        return Uri.EscapeDataString(id.Trim());
    }

    private static string OnlyDigits(string value) => new((value ?? string.Empty).Where(char.IsDigit).ToArray());
}
