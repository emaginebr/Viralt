using System;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Viralt.API.Auth;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Services;
using Viralt.DTO.Billing;
using Viralt.DTO.Domain;
using Viralt.DTO.Settings;
using AppStartup = Viralt.Application.Startup;

namespace Viralt.API.Controllers;

/// <summary>
/// Plans and payments of the signed-in account (feature 017, specs/017-asaas-plans/contracts/api-billing.md,
/// skill <c>pagamento-asaas</c>). Every route acts on the account of the caller only (no other account is
/// reachable: orders of others → 404). Routes that pay, change the plan or show payer data need an
/// interactive session (JWT; a personal access token gets 403 <c>INTERACTIVE_SESSION_REQUIRED</c>); the
/// reads <c>subscription</c>, <c>plan/preview</c>, <c>orders</c> and the polling accept a token too.
/// Routes with card or CPF/CNPJ data carry <see cref="SensitivePayloadAttribute"/>. The payment provider
/// never appears: no name, ids, URLs, card token nor provider messages in any answer.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class BillingController : ViraltControllerBase
{
    public const string BOLETO_CONTENT_TYPE = "application/pdf";

    private readonly AsaasSettings _asaasSettings;
    private readonly PaymentSettings _paymentSettings;
    private readonly IBillingService _billingService;
    private readonly ILogger<BillingController> _logger;

    public BillingController(IOptions<AsaasSettings> asaasSettings, IOptions<PaymentSettings> paymentSettings,
        IBillingService billingService = null, ILogger<BillingController> logger = null)
    {
        _asaasSettings = asaasSettings.Value;
        _paymentSettings = paymentSettings.Value;
        _billingService = billingService;
        _logger = logger;
    }

    /// <summary>
    /// Plan catalog (Free, Basic, Business, Enterprise) with prices and limits (<c>null</c> = unlimited) and
    /// the payment availability: <c>payments.enabled</c> is false while the payment provider is not
    /// configured (plans are shown, nothing is charged). Anonymous (landing page and panel).
    /// </summary>
    [AllowAnonymous]
    [HttpGet("plans")]
    [ProducesResponseType(typeof(BillingPlansResult), StatusCodes.Status200OK)]
    public IActionResult Plans()
    {
        try
        {
            return Ok(new BillingPlansResult
            {
                Sucesso = true,
                Mensagem = string.Empty,
                Erros = Array.Empty<string>(),
                Plans = PlanCatalog.All.Select(PlanInfo.From).ToList(),
                Payments = new PaymentsAvailabilityInfo
                {
                    Enabled = _asaasSettings.IsConfigured,
                    Methods = PaymentMethods.All.ToList(),
                    MinimumChargeBrl = _paymentSettings.EffectiveMinimumChargeBrl
                }
            });
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>
    /// Effective plan of the account, subscription status, next charge (date and amount), payment method,
    /// saved card (brand and last 4), scheduled change, cancellation, pending order, usage × limits.
    /// </summary>
    [Authorize]
    [HttpGet("subscription")]
    [ProducesResponseType(typeof(SubscriptionResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSubscription() => await Run(async () =>
        Ok(new SubscriptionResult { Sucesso = true, Subscription = await _billingService.GetSubscriptionAsync(CurrentUserId) }));

    /// <summary>Server-side quote of a plan change (upgrade with proportional credit, downgrade, same).</summary>
    [Authorize]
    [HttpGet("plan/preview")]
    [ProducesResponseType(typeof(PlanPreviewResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> Preview([FromQuery] string planKey) => await Run(async () =>
        Ok(new PlanPreviewResult { Sucesso = true, Preview = await _billingService.PreviewAsync(CurrentUserId, planKey) }));

    /// <summary>
    /// New subscription or upgrade with payment (PIX, boleto, card or saved card): 201 with the payment of
    /// the order (PIX QR Code / boleto line / card result). 402 <c>payment_refused</c>, 409
    /// <c>payment_pending</c>/<c>subscription_pending</c>, 400 <c>saved_card_unavailable</c>/<c>billing_profile_required</c>,
    /// 503 <c>payments_unavailable</c>.
    /// </summary>
    [Authorize(Policy = PersonalAccessTokenDefaults.INTERACTIVE_SESSION_POLICY)]
    [HttpPost("subscription")]
    [SensitivePayload]
    [EnableRateLimiting(AppStartup.PAYMENT_RATE_LIMIT_POLICY)]
    [ProducesResponseType(typeof(PaymentCheckoutResult), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(BillingErrorResult), StatusCodes.Status402PaymentRequired)]
    [ProducesResponseType(typeof(BillingErrorResult), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Subscribe([FromBody] SubscribeInfo input, CancellationToken cancellationToken) => await Run(async () =>
    {
        var payment = await _billingService.SubscribeAsync(CurrentUserId, input, RemoteIp(), cancellationToken);
        return StatusCode(StatusCodes.Status201Created, CheckoutResult(payment));
    });

    /// <summary>
    /// Scheduled downgrade (or free = cancel at the end of the period); with the current plan undoes the
    /// scheduled change or the cancellation. A more expensive plan answers 402 <c>payment_required</c>.
    /// </summary>
    [Authorize(Policy = PersonalAccessTokenDefaults.INTERACTIVE_SESSION_POLICY)]
    [HttpPut("plan")]
    [EnableRateLimiting(AppStartup.PAYMENT_RATE_LIMIT_POLICY)]
    [ProducesResponseType(typeof(StatusResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(BillingErrorResult), StatusCodes.Status402PaymentRequired)]
    public async Task<IActionResult> ChangePlan([FromBody] ChangePlanInfo input, CancellationToken cancellationToken) => await Run(async () =>
        Ok(Success(await _billingService.ChangePlanAsync(CurrentUserId, input?.PlanKey, cancellationToken))));

    /// <summary>Cancels the subscription: nothing more is charged and the plan lasts until <c>planRenewsAt</c>.</summary>
    [Authorize(Policy = PersonalAccessTokenDefaults.INTERACTIVE_SESSION_POLICY)]
    [HttpDelete("subscription")]
    [EnableRateLimiting(AppStartup.PAYMENT_RATE_LIMIT_POLICY)]
    [ProducesResponseType(typeof(StatusResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> CancelSubscription(CancellationToken cancellationToken) => await Run(async () =>
        Ok(Success(await _billingService.CancelSubscriptionAsync(CurrentUserId, cancellationToken))));

    /// <summary>Replaces the card of the next charges of a card subscription (typed card or saved card).</summary>
    [Authorize(Policy = PersonalAccessTokenDefaults.INTERACTIVE_SESSION_POLICY)]
    [HttpPut("subscription/card")]
    [SensitivePayload]
    [EnableRateLimiting(AppStartup.PAYMENT_RATE_LIMIT_POLICY)]
    [ProducesResponseType(typeof(SavedCardResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateSubscriptionCard([FromBody] UpdateSubscriptionCardInfo input, CancellationToken cancellationToken) =>
        await Run(async () => Ok(await _billingService.UpdateSubscriptionCardAsync(CurrentUserId, input, RemoteIp(), cancellationToken)));

    /// <summary>Payer data (name and CPF/CNPJ masked).</summary>
    [Authorize(Policy = PersonalAccessTokenDefaults.INTERACTIVE_SESSION_POLICY)]
    [HttpGet("profile")]
    [ProducesResponseType(typeof(BillingProfileResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetProfile() => await Run(async () =>
        Ok(new BillingProfileResult { Sucesso = true, Profile = await _billingService.GetProfileAsync(CurrentUserId) }));

    /// <summary>Saves the payer data; a new CPF/CNPJ removes the saved card.</summary>
    [Authorize(Policy = PersonalAccessTokenDefaults.INTERACTIVE_SESSION_POLICY)]
    [HttpPut("profile")]
    [SensitivePayload]
    [EnableRateLimiting(AppStartup.PAYMENT_RATE_LIMIT_POLICY)]
    [ProducesResponseType(typeof(BillingProfileResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateProfile([FromBody] BillingProfileInfo input) => await Run(async () =>
    {
        var (profile, message) = await _billingService.UpdateProfileAsync(CurrentUserId, input);
        return Ok(new BillingProfileResult { Sucesso = true, Mensagem = message, Profile = profile });
    });

    /// <summary>Saved card (brand and last 4 only) or <c>card: null</c>.</summary>
    [Authorize(Policy = PersonalAccessTokenDefaults.INTERACTIVE_SESSION_POLICY)]
    [HttpGet("saved-card")]
    [ProducesResponseType(typeof(SavedCardResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSavedCard() => await Run(async () =>
        Ok(new SavedCardResult { Sucesso = true, Card = await _billingService.GetSavedCardAsync(CurrentUserId) }));

    /// <summary>Removes the saved card (active subscriptions keep their card).</summary>
    [Authorize(Policy = PersonalAccessTokenDefaults.INTERACTIVE_SESSION_POLICY)]
    [HttpDelete("saved-card")]
    [ProducesResponseType(typeof(StatusResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> DeleteSavedCard() => await Run(async () =>
    {
        await _billingService.DeleteSavedCardAsync(CurrentUserId);
        return Ok(Success(BillingMessages.CARD_REMOVED));
    });

    /// <summary>Payment history of the account, most recent first (<c>skip</c>, <c>take</c> default 20, max 100).</summary>
    [Authorize]
    [HttpGet("orders")]
    [ProducesResponseType(typeof(OrderListResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListOrders([FromQuery] int skip = 0, [FromQuery] int take = BillingService.DEFAULT_TAKE) =>
        await Run(async () => Ok(await _billingService.ListOrdersAsync(CurrentUserId, skip, take)));

    /// <summary>Status of an order + PIX/boleto data (polling of the checkout; the provider is read at most every 30 s).</summary>
    [Authorize]
    [HttpGet("orders/{orderId}/payment")]
    [ProducesResponseType(typeof(PaymentCheckoutResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOrderPayment(long orderId, CancellationToken cancellationToken) => await Run(async () =>
        Ok(CheckoutResult(await _billingService.GetOrderPaymentAsync(CurrentUserId, orderId, cancellationToken))));

    /// <summary>PDF of the boleto, served by the API itself (the provider address never reaches the browser).</summary>
    [Authorize]
    [HttpGet("orders/{orderId}/boleto.pdf")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetBoletoPdf(long orderId, CancellationToken cancellationToken) => await Run(async () =>
    {
        var pdf = await _billingService.GetBoletoPdfAsync(CurrentUserId, orderId, cancellationToken);
        Response.Headers.CacheControl = "private, no-store";
        return File(pdf, BOLETO_CONTENT_TYPE, $"boleto-{orderId}.pdf");
    });

    /// <summary>Cancels a pending order (first charge or upgrade). Renewals are canceled with the subscription (400).</summary>
    [Authorize(Policy = PersonalAccessTokenDefaults.INTERACTIVE_SESSION_POLICY)]
    [HttpPost("orders/{orderId}/cancel")]
    [EnableRateLimiting(AppStartup.PAYMENT_RATE_LIMIT_POLICY)]
    [ProducesResponseType(typeof(PaymentCheckoutResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> CancelOrder(long orderId, CancellationToken cancellationToken) => await Run(async () =>
        Ok(CheckoutResult(await _billingService.CancelOrderAsync(CurrentUserId, orderId, cancellationToken))));

    #region Helpers

    private async Task<IActionResult> Run(Func<Task<IActionResult>> action)
    {
        try
        {
            return await action();
        }
        catch (BillingException billing)
        {
            return StatusCode(billing.StatusCode, new BillingErrorResult
            {
                Sucesso = false,
                Mensagem = billing.Message,
                Erros = new[] { billing.Message },
                Code = billing.Code,
                Payment = billing.Payment,
                PendingOrderId = billing.PendingOrderId,
                RequiresPayment = billing.Code == BillingCodes.PAYMENT_REQUIRED ? true : null,
                PlanKey = billing.PlanKey
            });
        }
        catch (Exception ex) when (ex is NotFoundException or DomainValidationException or ForbiddenException or ConflictException
                                       or UnauthorizedException or PlanLimitException)
        {
            return HandleException(ex);
        }
        catch (OperationCanceledException) when (HttpContext?.RequestAborted.IsCancellationRequested == true)
        {
            return StatusCode(499);
        }
        catch (Exception ex)
        {
            // Never the exception text (it may come from the provider adapter): fixed message only.
            _logger?.LogError(ex, "Falha inesperada na rota de cobrança {Path}.", HttpContext?.Request.Path.Value);
            return StatusCode(StatusCodes.Status500InternalServerError, Fail(BillingMessages.UNEXPECTED));
        }
    }

    private static PaymentCheckoutResult CheckoutResult(PaymentCheckoutInfo payment) => new()
    {
        Sucesso = true,
        Mensagem = payment?.Message,
        Erros = Array.Empty<string>(),
        Payment = payment
    };

    private static StatusResult Success(string message) => new()
    {
        Sucesso = true,
        Mensagem = message,
        Erros = Array.Empty<string>()
    };

    /// <summary>Buyer IP (required by card payments). Behind the ingress it comes from X-Forwarded-For (UseForwardedHeaders).</summary>
    private string RemoteIp()
    {
        var ip = HttpContext?.Connection.RemoteIpAddress;
        if (ip == null)
            return null;
        if (ip.IsIPv4MappedToIPv6)
            ip = ip.MapToIPv4();
        return IPAddress.IsLoopback(ip) ? "127.0.0.1" : ip.ToString();
    }

    #endregion
}
