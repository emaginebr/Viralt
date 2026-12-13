using Viralt.DTO.Asaas;

namespace Viralt.Infra.Interfaces.AppServices;

/// <summary>
/// Payment provider REST API v3 (skill <c>dotnet-asaas</c>, feature 017). Every failure throws
/// <see cref="AsaasException"/> (technical, never shown to the user); reads of a missing resource answer
/// <c>null</c>. Only the domain services of the billing call it.
/// </summary>
public interface IAsaasAppService
{
    /// <summary>True when the API key is configured (payments enabled).</summary>
    bool IsConfigured { get; }

    // Customers
    Task<AsaasCustomerInfo> CreateCustomerAsync(AsaasCustomerRequest request, CancellationToken cancellationToken = default);
    Task<AsaasCustomerInfo> FindCustomerByCpfCnpjAsync(string cpfCnpj, CancellationToken cancellationToken = default);
    Task<AsaasCustomerInfo> GetCustomerAsync(string customerId, CancellationToken cancellationToken = default);

    // Payments
    Task<AsaasPaymentInfo> CreatePaymentAsync(AsaasPaymentRequest request, CancellationToken cancellationToken = default);
    Task<AsaasPaymentInfo> GetPaymentAsync(string paymentId, CancellationToken cancellationToken = default);
    Task<AsaasPixQrCodeInfo> GetPixQrCodeAsync(string paymentId, CancellationToken cancellationToken = default);
    Task<AsaasBoletoInfo> GetBoletoAsync(string paymentId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Downloads the boleto PDF of <paramref name="paymentId"/> (the provider page is never shown to the
    /// user: the API serves the bytes). Null when there is no PDF.
    /// </summary>
    Task<byte[]> DownloadBoletoPdfAsync(string paymentId, CancellationToken cancellationToken = default);

    Task<AsaasPaymentInfo> RefundPaymentAsync(string paymentId, AsaasRefundRequest request = null, CancellationToken cancellationToken = default);
    Task DeletePaymentAsync(string paymentId, CancellationToken cancellationToken = default);

    // Card
    Task<AsaasCreditCardResult> TokenizeCreditCardAsync(AsaasTokenizeCardRequest request, CancellationToken cancellationToken = default);

    // Subscriptions
    Task<AsaasSubscriptionInfo> CreateSubscriptionAsync(AsaasSubscriptionRequest request, CancellationToken cancellationToken = default);
    Task<AsaasSubscriptionInfo> GetSubscriptionAsync(string subscriptionId, CancellationToken cancellationToken = default);
    Task<AsaasSubscriptionInfo> UpdateSubscriptionAsync(string subscriptionId, AsaasSubscriptionUpdateRequest request, CancellationToken cancellationToken = default);
    Task<AsaasSubscriptionInfo> UpdateSubscriptionCreditCardAsync(string subscriptionId, AsaasSubscriptionCardRequest request, CancellationToken cancellationToken = default);
    Task DeleteSubscriptionAsync(string subscriptionId, CancellationToken cancellationToken = default);
    Task<List<AsaasPaymentInfo>> ListSubscriptionPaymentsAsync(string subscriptionId, CancellationToken cancellationToken = default);
}
