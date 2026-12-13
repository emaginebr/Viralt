namespace Viralt.Domain.Models;

/// <summary>
/// Webhook notice of the payment provider (table <c>payment_events</c>, feature 017): the unique
/// <see cref="GatewayEventId"/> makes the webhook idempotent. The body is never stored nor logged
/// (it carries name, CPF and e-mail of the payer).
/// </summary>
public class PaymentEvent
{
    public const string RESULT_RECEIVED = "received";
    public const string RESULT_APPLIED = "applied";
    public const string RESULT_IGNORED = "ignored";
    public const string RESULT_DUPLICATE = "duplicate";
    public const string RESULT_UNKNOWN_PAYMENT = "unknown_payment";
    public const string RESULT_AMOUNT_MISMATCH = "amount_mismatch";
    public const string RESULT_ERROR = "error";

    public long PaymentEventId { get; set; }
    public string GatewayEventId { get; set; }
    public string Event { get; set; }
    public string GatewayPaymentId { get; set; }
    public DateTime ReceivedAt { get; set; }
    public DateTime? ProcessedAt { get; set; }
    public string Result { get; set; }
}
