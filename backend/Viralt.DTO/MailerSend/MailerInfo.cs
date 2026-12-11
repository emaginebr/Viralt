using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Viralt.DTO.MailerSend
{
    public class MailerInfo
    {
        /// <summary>
        /// Sender. Null = <c>MailerSend__FromEmail</c>/<c>MailerSend__FromName</c>; with only a name (feature
        /// 014, "{brand} via Viralt"), the address still comes from <c>MailerSend__FromEmail</c> (verified domain).
        /// </summary>
        [JsonProperty("from")]
        public MailerRecipientInfo From {  get; set; }
        [JsonProperty("to")]
        public IList<MailerRecipientInfo> To {  get; set; }
        /// <summary>
        /// Optional reply address (feature 014: contact e-mail of the campaign brand in participant
        /// e-mails). Omitted from the JSON when null.
        /// </summary>
        [JsonProperty("reply_to")]
        public MailerRecipientInfo ReplyTo { get; set; }
        [JsonProperty("subject")]
        public string Subject { get; set; }
        [JsonProperty("text")]
        public string Text { get; set; }
        [JsonProperty("html")]
        public string Html { get; set; }
        /// <summary>Up to 5 tags (each up to 191 characters); the template id, to trace in the MailerSend panel.</summary>
        [JsonProperty("tags")]
        public IList<string> Tags { get; set; }
    }
}
