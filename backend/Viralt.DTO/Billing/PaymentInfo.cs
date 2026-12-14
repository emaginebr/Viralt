using System;
using System.Text.Json.Serialization;
using Viralt.DTO.Domain;

namespace Viralt.DTO.Billing;

/// <summary>Card typed in the checkout. Never stored nor logged (FR-007).</summary>
public class PaymentCreditCardInfo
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

    /// <summary>Card and payer data never reach a log.</summary>
    public override string ToString() => "***";
}

/// <summary>Card holder data required by credit card payments.</summary>
public class PaymentCardHolderInfo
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
    public string Phone { get; set; }

    /// <summary>Card and payer data never reach a log.</summary>
    public override string ToString() => "***";
}

/// <summary>Payment input (skill <c>pagamento-asaas</c>, references/api-e-erros.md).</summary>
public class PaymentInfo
{
    /// <summary><see cref="PaymentMethods"/>.</summary>
    [JsonPropertyName("method")]
    public string Method { get; set; }

    [JsonPropertyName("creditCard")]
    public PaymentCreditCardInfo CreditCard { get; set; }

    [JsonPropertyName("creditCardHolder")]
    public PaymentCardHolderInfo CreditCardHolder { get; set; }

    /// <summary>Consent to keep the card (encrypted provider reference only) for the renewals.</summary>
    [JsonPropertyName("saveCard")]
    public bool SaveCard { get; set; }

    [JsonPropertyName("useSavedCard")]
    public bool UseSavedCard { get; set; }

    /// <summary>Card and payer data never reach a log.</summary>
    public override string ToString() => "***";
}

/// <summary>Body of <c>POST api/Billing/subscription</c>.</summary>
public class SubscribeInfo
{
    [JsonPropertyName("planKey")]
    public string PlanKey { get; set; }

    [JsonPropertyName("payment")]
    public PaymentInfo Payment { get; set; }
}

/// <summary>Body of <c>PUT api/Billing/plan</c>.</summary>
public class ChangePlanInfo
{
    [JsonPropertyName("planKey")]
    public string PlanKey { get; set; }
}

public class CheckoutPixInfo
{
    [JsonPropertyName("qrCodeImage")]
    public string QrCodeImage { get; set; }

    [JsonPropertyName("copyPaste")]
    public string CopyPaste { get; set; }

    [JsonPropertyName("expiresAt")]
    public DateTime? ExpiresAt { get; set; }
}

public class CheckoutBoletoInfo
{
    [JsonPropertyName("digitableLine")]
    public string DigitableLine { get; set; }

    /// <summary>Always an address of the API itself, never of the provider.</summary>
    [JsonPropertyName("pdfUrl")]
    public string PdfUrl { get; set; }
}

public class CheckoutCardInfo
{
    [JsonPropertyName("brand")]
    public string Brand { get; set; }

    [JsonPropertyName("last4")]
    public string Last4 { get; set; }
}

/// <summary>Payment output (skill <c>pagamento-asaas</c>); also the polling answer.</summary>
public class PaymentCheckoutInfo
{
    [JsonPropertyName("orderId")]
    public long OrderId { get; set; }

    /// <summary><see cref="CheckoutStatuses"/>.</summary>
    [JsonPropertyName("status")]
    public string Status { get; set; }

    [JsonPropertyName("method")]
    public string Method { get; set; }

    [JsonPropertyName("amount")]
    public decimal Amount { get; set; }

    [JsonPropertyName("listAmount")]
    public decimal ListAmount { get; set; }

    [JsonPropertyName("prorationCredit")]
    public decimal ProrationCredit { get; set; }

    [JsonPropertyName("dueDate")]
    public DateTime? DueDate { get; set; }

    [JsonPropertyName("pix")]
    public CheckoutPixInfo Pix { get; set; }

    [JsonPropertyName("boleto")]
    public CheckoutBoletoInfo Boleto { get; set; }

    [JsonPropertyName("card")]
    public CheckoutCardInfo Card { get; set; }

    [JsonPropertyName("message")]
    public string Message { get; set; }

    /// <summary><c>null</c> without <c>saveCard</c>; true saved; false not possible (the purchase went on).</summary>
    [JsonPropertyName("cardSaved")]
    public bool? CardSaved { get; set; }

    [JsonPropertyName("cardSavedMessage")]
    public string CardSavedMessage { get; set; }

    /// <summary><see cref="OrderKinds"/>.</summary>
    [JsonPropertyName("kind")]
    public string Kind { get; set; }

    /// <summary>Pending renewal due later than the notice window: next charge, not a pending payment.</summary>
    [JsonPropertyName("upcoming")]
    public bool Upcoming { get; set; }

    /// <summary>True when <c>POST api/Billing/orders/{id}/cancel</c> accepts this order.</summary>
    [JsonPropertyName("canCancel")]
    public bool CanCancel { get; set; }
}

public class PaymentCheckoutResult : CodedStatusResult
{
    [JsonPropertyName("payment")]
    public PaymentCheckoutInfo Payment { get; set; }
}
