using System;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Viralt.API.Auth;
using Viralt.Domain.Interfaces.Services;
using Viralt.DTO.Asaas;
using Viralt.DTO.Settings;

namespace Viralt.API.Controllers;

/// <summary>
/// Payment notices of the provider (feature 017, contracts/api-billing.md "Webhook", skill
/// <c>pagamento-asaas</c>). Anonymous route authenticated by the shared token of the header
/// <c>asaas-access-token</c>, compared in constant time (401 without reading the body). Every authentic
/// notice answers 200 after being recorded in <c>payment_events</c> (duplicates included), because a
/// non-2xx answer pauses the provider queue; the payment is applied only after reading the charge again
/// at the provider. The body is never logged nor stored.
/// </summary>
[ApiController]
[AllowAnonymous]
[AllowUnconfirmedEmail]
[Route("api/webhooks/payments")]
public class PaymentWebhookController : ControllerBase
{
    public const string TOKEN_HEADER = "asaas-access-token";
    public const long MAX_BODY_BYTES = 256 * 1024;

    private static readonly JsonSerializerOptions JSON_OPTIONS = new() { PropertyNameCaseInsensitive = true };

    private readonly IPaymentWebhookService _webhookService;
    private readonly AsaasSettings _settings;
    private readonly ILogger<PaymentWebhookController> _logger;

    public PaymentWebhookController(IPaymentWebhookService webhookService, IOptions<AsaasSettings> settings,
        ILogger<PaymentWebhookController> logger = null)
    {
        _webhookService = webhookService;
        _settings = settings.Value;
        _logger = logger;
    }

    /// <summary>Receives a payment notice. 200 <c>{ received: true }</c>; 401 with a missing or wrong token.</summary>
    [HttpPost]
    [RequestSizeLimit(MAX_BODY_BYTES)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Receive(CancellationToken cancellationToken)
    {
        if (!IsAuthentic(Request.Headers[TOKEN_HEADER].ToString()))
        {
            _logger?.LogWarning("Aviso de pagamento recusado: token ausente ou inválido.");
            return Unauthorized();
        }

        AsaasWebhookEvent notice = null;
        try
        {
            notice = await JsonSerializer.DeserializeAsync<AsaasWebhookEvent>(Request.Body, JSON_OPTIONS, cancellationToken);
        }
        catch (JsonException)
        {
            _logger?.LogWarning("Aviso de pagamento com corpo inválido ignorado.");
        }
        catch (BadHttpRequestException)
        {
            _logger?.LogWarning("Aviso de pagamento acima do tamanho máximo ignorado.");
        }

        if (notice != null)
        {
            try
            {
                await _webhookService.HandleAsync(notice, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Always 200: the reconciliation reads the pending orders again.
                _logger?.LogError(ex, "Falha ao registrar o aviso de pagamento.");
            }
        }
        return Ok(new { received = true });
    }

    /// <summary>Constant-time comparison (SHA-256 of both sides, so the length does not leak either).</summary>
    private bool IsAuthentic(string received)
    {
        if (string.IsNullOrWhiteSpace(_settings.WebhookToken) || string.IsNullOrEmpty(received))
            return false;
        var expected = SHA256.HashData(Encoding.UTF8.GetBytes(_settings.WebhookToken));
        var actual = SHA256.HashData(Encoding.UTF8.GetBytes(received));
        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }
}
