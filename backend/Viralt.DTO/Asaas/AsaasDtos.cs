using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Viralt.DTO.Asaas;

// Contracts of the payment provider REST API v3 (skill dotnet-asaas, feature 017). Server-side only:
// none of these types is ever returned to the user (the API answers with the neutral DTOs of
// Viralt.DTO.Billing). Card and token holders override ToString() so they never reach a log.

public static class AsaasBillingType
{
    public const string PIX = "PIX";
    public const string BOLETO = "BOLETO";
    public const string CREDIT_CARD = "CREDIT_CARD";
    public const string UNDEFINED = "UNDEFINED";
}

public static class AsaasPaymentStatus
{
    public const string PENDING = "PENDING";
    public const string AWAITING_RISK_ANALYSIS = "AWAITING_RISK_ANALYSIS";
    public const string CONFIRMED = "CONFIRMED";
    public const string RECEIVED = "RECEIVED";
    public const string RECEIVED_IN_CASH = "RECEIVED_IN_CASH";
    public const string OVERDUE = "OVERDUE";
    public const string REFUNDED = "REFUNDED";
    public const string REFUND_REQUESTED = "REFUND_REQUESTED";
    public const string REFUND_IN_PROGRESS = "REFUND_IN_PROGRESS";
    public const string CHARGEBACK_REQUESTED = "CHARGEBACK_REQUESTED";
    public const string CHARGEBACK_DISPUTE = "CHARGEBACK_DISPUTE";
    public const string AWAITING_CHARGEBACK_REVERSAL = "AWAITING_CHARGEBACK_REVERSAL";
    public const string DUNNING_REQUESTED = "DUNNING_REQUESTED";
}

public static class AsaasSubscriptionCycle
{
    public const string MONTHLY = "MONTHLY";
    public const string YEARLY = "YEARLY";
}

/// <summary>Webhook events that only arrive by notice (the re-read payment does not tell them apart).</summary>
public static class AsaasWebhookEvents
{
    public const string PAYMENT_CREATED = "PAYMENT_CREATED";
    public const string PAYMENT_CREDIT_CARD_CAPTURE_REFUSED = "PAYMENT_CREDIT_CARD_CAPTURE_REFUSED";
    public const string PAYMENT_REPROVED_BY_RISK_ANALYSIS = "PAYMENT_REPROVED_BY_RISK_ANALYSIS";
    public const string PAYMENT_DELETED = "PAYMENT_DELETED";
    public const string PAYMENT_OVERDUE = "PAYMENT_OVERDUE";
    public const string PREFIX_PAYMENT = "PAYMENT_";
}

/// <summary>Error codes of the provider that the system interprets.</summary>
public static class AsaasErrorCodes
{
    /// <summary>Credit card refused by the issuer (the only refusal answered as 402).</summary>
    public const string INVALID_CREDIT_CARD = "invalid_creditCard";
}

public class AsaasCustomerRequest
{
    [JsonPropertyName("name")]
    public string Name { get; set; }

    [JsonPropertyName("cpfCnpj")]
    public string CpfCnpj { get; set; }

    [JsonPropertyName("email")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Email { get; set; }

    [JsonPropertyName("externalReference")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string ExternalReference { get; set; }

    /// <summary>true = the provider sends no e-mail/SMS to the payer (the e-mails are the system's).</summary>
    [JsonPropertyName("notificationDisabled")]
    public bool NotificationDisabled { get; set; } = true;

    public override string ToString() => "AsaasCustomerRequest(***)";
}

public class AsaasCustomerInfo
{
    [JsonPropertyName("id")]
    public string Id { get; set; }

    [JsonPropertyName("deleted")]
    public bool Deleted { get; set; }
}

public class AsaasListResponse<T>
{
    [JsonPropertyName("hasMore")]
    public bool HasMore { get; set; }

    [JsonPropertyName("totalCount")]
    public int TotalCount { get; set; }

    [JsonPropertyName("data")]
    public List<T> Data { get; set; } = new();
}

/// <summary>Card typed by the buyer. Lives only during the request; never stored nor logged.</summary>
public class AsaasCreditCardInfo
{
    [JsonPropertyName("holderName")]
    public string HolderName { get; set; }

    [JsonPropertyName("number")]
    public string Number { get; set; }

    [JsonPropertyName("expiryMonth")]
    public string ExpiryMonth { get; set; }

    [JsonPropertyName("expiryYear")]
    public string ExpiryYear { get; set; }

    [JsonPropertyName("ccv")]
    public string Ccv { get; set; }

    public override string ToString() => "***";
}

/// <summary>Card holder data (required by card payments). Never stored nor logged.</summary>
public class AsaasCreditCardHolderInfo
{
    [JsonPropertyName("name")]
    public string Name { get; set; }

    [JsonPropertyName("email")]
    public string Email { get; set; }

    [JsonPropertyName("cpfCnpj")]
    public string CpfCnpj { get; set; }

    [JsonPropertyName("postalCode")]
    public string PostalCode { get; set; }

    [JsonPropertyName("addressNumber")]
    public string AddressNumber { get; set; }

    [JsonPropertyName("phone")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Phone { get; set; }

    [JsonPropertyName("mobilePhone")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string MobilePhone { get; set; }

    public override string ToString() => "***";
}

public class AsaasPaymentRequest
{
    [JsonPropertyName("customer")]
    public string Customer { get; set; }

    [JsonPropertyName("billingType")]
    public string BillingType { get; set; } = AsaasBillingType.PIX;

    [JsonPropertyName("value")]
    public decimal Value { get; set; }

    /// <summary>yyyy-MM-dd.</summary>
    [JsonPropertyName("dueDate")]
    public string DueDate { get; set; }

    [JsonPropertyName("description")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Description { get; set; }

    [JsonPropertyName("externalReference")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string ExternalReference { get; set; }

    [JsonPropertyName("creditCard")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AsaasCreditCardInfo CreditCard { get; set; }

    [JsonPropertyName("creditCardHolderInfo")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AsaasCreditCardHolderInfo CreditCardHolderInfo { get; set; }

    [JsonPropertyName("creditCardToken")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string CreditCardToken { get; set; }

    /// <summary>Buyer IP: required with a card.</summary>
    [JsonPropertyName("remoteIp")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string RemoteIp { get; set; }

    public override string ToString() => $"AsaasPaymentRequest({BillingType}, {Value})";
}

public class AsaasCreditCardResult
{
    /// <summary>Last 4 digits only.</summary>
    [JsonPropertyName("creditCardNumber")]
    public string CreditCardNumber { get; set; }

    [JsonPropertyName("creditCardBrand")]
    public string CreditCardBrand { get; set; }

    [JsonPropertyName("creditCardToken")]
    public string CreditCardToken { get; set; }

    public override string ToString() => $"Card({CreditCardBrand}, ***)";
}

public class AsaasPaymentInfo
{
    [JsonPropertyName("id")]
    public string Id { get; set; }

    [JsonPropertyName("customer")]
    public string Customer { get; set; }

    [JsonPropertyName("subscription")]
    public string Subscription { get; set; }

    [JsonPropertyName("billingType")]
    public string BillingType { get; set; }

    [JsonPropertyName("status")]
    public string Status { get; set; }

    [JsonPropertyName("value")]
    public decimal Value { get; set; }

    [JsonPropertyName("netValue")]
    public decimal? NetValue { get; set; }

    [JsonPropertyName("dueDate")]
    public string DueDate { get; set; }

    [JsonPropertyName("paymentDate")]
    public string PaymentDate { get; set; }

    [JsonPropertyName("confirmedDate")]
    public string ConfirmedDate { get; set; }

    [JsonPropertyName("externalReference")]
    public string ExternalReference { get; set; }

    /// <summary>Provider page of the boleto PDF: only downloaded by the API (proxy), never shown.</summary>
    [JsonPropertyName("bankSlipUrl")]
    public string BankSlipUrl { get; set; }

    [JsonPropertyName("deleted")]
    public bool Deleted { get; set; }

    [JsonPropertyName("creditCard")]
    public AsaasCreditCardResult CreditCard { get; set; }

    public override string ToString() => $"Payment({Id}, {Status}, {Value})";
}

public class AsaasTokenizeCardRequest
{
    [JsonPropertyName("customer")]
    public string Customer { get; set; }

    [JsonPropertyName("creditCard")]
    public AsaasCreditCardInfo CreditCard { get; set; } = new();

    [JsonPropertyName("creditCardHolderInfo")]
    public AsaasCreditCardHolderInfo CreditCardHolderInfo { get; set; } = new();

    [JsonPropertyName("remoteIp")]
    public string RemoteIp { get; set; }

    public override string ToString() => "AsaasTokenizeCardRequest(***)";
}

public class AsaasPixQrCodeInfo
{
    /// <summary>PNG in base64.</summary>
    [JsonPropertyName("encodedImage")]
    public string EncodedImage { get; set; }

    /// <summary>PIX copy and paste.</summary>
    [JsonPropertyName("payload")]
    public string Payload { get; set; }

    [JsonPropertyName("expirationDate")]
    public string ExpirationDate { get; set; }
}

public class AsaasBoletoInfo
{
    [JsonPropertyName("identificationField")]
    public string IdentificationField { get; set; }

    [JsonPropertyName("nossoNumero")]
    public string NossoNumero { get; set; }

    [JsonPropertyName("barCode")]
    public string BarCode { get; set; }
}

public class AsaasRefundRequest
{
    [JsonPropertyName("value")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? Value { get; set; }

    [JsonPropertyName("description")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Description { get; set; }
}

public class AsaasSubscriptionRequest
{
    [JsonPropertyName("customer")]
    public string Customer { get; set; }

    [JsonPropertyName("billingType")]
    public string BillingType { get; set; } = AsaasBillingType.CREDIT_CARD;

    [JsonPropertyName("value")]
    public decimal Value { get; set; }

    /// <summary>yyyy-MM-dd of the first charge.</summary>
    [JsonPropertyName("nextDueDate")]
    public string NextDueDate { get; set; }

    [JsonPropertyName("cycle")]
    public string Cycle { get; set; } = AsaasSubscriptionCycle.MONTHLY;

    [JsonPropertyName("description")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Description { get; set; }

    [JsonPropertyName("externalReference")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string ExternalReference { get; set; }

    [JsonPropertyName("creditCard")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AsaasCreditCardInfo CreditCard { get; set; }

    [JsonPropertyName("creditCardHolderInfo")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AsaasCreditCardHolderInfo CreditCardHolderInfo { get; set; }

    [JsonPropertyName("creditCardToken")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string CreditCardToken { get; set; }

    [JsonPropertyName("remoteIp")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string RemoteIp { get; set; }

    public override string ToString() => $"AsaasSubscriptionRequest({BillingType}, {Value}, {NextDueDate})";
}

/// <summary>Partial update of a subscription (<c>PUT subscriptions/{id}</c>): only the filled fields are sent.</summary>
public class AsaasSubscriptionUpdateRequest
{
    [JsonPropertyName("value")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? Value { get; set; }

    [JsonPropertyName("nextDueDate")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string NextDueDate { get; set; }

    [JsonPropertyName("billingType")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string BillingType { get; set; }

    [JsonPropertyName("updatePendingPayments")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? UpdatePendingPayments { get; set; }
}

/// <summary>Card change of a subscription without a charge (<c>PUT subscriptions/{id}/creditCard</c>).</summary>
public class AsaasSubscriptionCardRequest
{
    [JsonPropertyName("creditCard")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AsaasCreditCardInfo CreditCard { get; set; }

    [JsonPropertyName("creditCardHolderInfo")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AsaasCreditCardHolderInfo CreditCardHolderInfo { get; set; }

    [JsonPropertyName("creditCardToken")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string CreditCardToken { get; set; }

    [JsonPropertyName("remoteIp")]
    public string RemoteIp { get; set; }

    public override string ToString() => "AsaasSubscriptionCardRequest(***)";
}

public class AsaasSubscriptionInfo
{
    [JsonPropertyName("id")]
    public string Id { get; set; }

    [JsonPropertyName("customer")]
    public string Customer { get; set; }

    [JsonPropertyName("status")]
    public string Status { get; set; }

    [JsonPropertyName("value")]
    public decimal Value { get; set; }

    [JsonPropertyName("nextDueDate")]
    public string NextDueDate { get; set; }

    [JsonPropertyName("billingType")]
    public string BillingType { get; set; }

    [JsonPropertyName("externalReference")]
    public string ExternalReference { get; set; }

    [JsonPropertyName("deleted")]
    public bool Deleted { get; set; }

    [JsonPropertyName("creditCard")]
    public AsaasCreditCardResult CreditCard { get; set; }
}

public class AsaasWebhookEvent
{
    [JsonPropertyName("id")]
    public string Id { get; set; }

    [JsonPropertyName("event")]
    public string Event { get; set; }

    [JsonPropertyName("dateCreated")]
    public string DateCreated { get; set; }

    [JsonPropertyName("payment")]
    public AsaasPaymentInfo Payment { get; set; }

    public override string ToString() => $"WebhookEvent({Id}, {Event})";
}

public class AsaasErrorItem
{
    [JsonPropertyName("code")]
    public string Code { get; set; }

    [JsonPropertyName("description")]
    public string Description { get; set; }
}

public class AsaasErrorResponse
{
    [JsonPropertyName("errors")]
    public List<AsaasErrorItem> Errors { get; set; }
}
