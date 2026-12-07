using System.Collections.Generic;

namespace Viralt.DTO.MailerSend;

/// <summary>E-mail accepted by MailerSend (HTTP 202).</summary>
public class MailerSendResult
{
    /// <summary><c>x-message-id</c> (null when every recipient was suppressed).</summary>
    public string MessageId { get; set; }
    /// <summary><c>x-send-paused: true</c>: sending is paused on the account.</summary>
    public bool Paused { get; set; }
    /// <summary>Recipients suppressed by MailerSend (blocklist, bounce, spam complaint...).</summary>
    public List<string> SuppressedRecipients { get; set; } = new();
    /// <summary><c>ALL_SUPPRESSED</c>: nobody received the e-mail.</summary>
    public bool AllSuppressed { get; set; }
    /// <summary><c>x-apiquota-remaining</c>: requests left in the daily quota.</summary>
    public int? QuotaRemaining { get; set; }
}
