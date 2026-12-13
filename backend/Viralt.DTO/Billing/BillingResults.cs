using System.Text.Json.Serialization;
using Viralt.DTO.Domain;

namespace Viralt.DTO.Billing;

/// <summary>Answer of <c>GET/DELETE api/Billing/saved-card</c> and <c>PUT api/Billing/subscription/card</c>.</summary>
public class SavedCardResult : StatusResult
{
    /// <summary>Brand and last 4 digits only; <c>null</c> without a saved card.</summary>
    [JsonPropertyName("card")]
    public SavedCardInfo Card { get; set; }

    /// <summary><c>PUT subscription/card</c> with <c>saveCard</c>: same meaning as in <see cref="PaymentCheckoutInfo"/>.</summary>
    [JsonPropertyName("cardSaved")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? CardSaved { get; set; }

    [JsonPropertyName("cardSavedMessage")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string CardSavedMessage { get; set; }
}

/// <summary>Answer of <c>GET/PUT api/Billing/profile</c> (<c>profile</c> is <c>null</c> while not filled).</summary>
public class BillingProfileResult : StatusResult
{
    [JsonPropertyName("profile")]
    public BillingProfileInfo Profile { get; set; }
}

/// <summary>Body of <c>PUT api/Billing/subscription/card</c>: a new card typed, or the saved card.</summary>
public class UpdateSubscriptionCardInfo
{
    [JsonPropertyName("creditCard")]
    public PaymentCreditCardInfo CreditCard { get; set; }

    [JsonPropertyName("creditCardHolder")]
    public PaymentCardHolderInfo CreditCardHolder { get; set; }

    /// <summary>Consent to keep the new card (encrypted reference) for the next purchases.</summary>
    [JsonPropertyName("saveCard")]
    public bool SaveCard { get; set; }

    /// <summary>Uses the saved card (no card data in the body).</summary>
    [JsonPropertyName("useSavedCard")]
    public bool UseSavedCard { get; set; }

    public override string ToString() => "UpdateSubscriptionCardInfo(***)";
}

/// <summary>
/// Error of the billing routes (402/409/400/503 with a stable <c>code</c>): <c>payment</c> carries the
/// order on <c>payment_refused</c>/<c>payment_pending</c>; <c>pendingOrderId</c> on
/// <c>subscription_pending</c>; <c>requiresPayment</c>/<c>planKey</c> on <c>payment_required</c>.
/// </summary>
public class BillingErrorResult : CodedStatusResult
{
    [JsonPropertyName("payment")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PaymentCheckoutInfo Payment { get; set; }

    [JsonPropertyName("pendingOrderId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? PendingOrderId { get; set; }

    [JsonPropertyName("requiresPayment")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? RequiresPayment { get; set; }

    [JsonPropertyName("planKey")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string PlanKey { get; set; }
}
