using System.Collections.Generic;
using Newtonsoft.Json;

namespace Viralt.DTO.MailerSend;

/// <summary>202 with JSON: suppression warnings (<c>SOME_SUPPRESSED</c> / <c>ALL_SUPPRESSED</c>).</summary>
public class MailerWarningResponse
{
    [JsonProperty("message")]
    public string Message { get; set; }

    [JsonProperty("warnings")]
    public IList<MailerWarningInfo> Warnings { get; set; }
}

public class MailerWarningInfo
{
    [JsonProperty("type")]
    public string Type { get; set; }

    [JsonProperty("warning")]
    public string Warning { get; set; }

    [JsonProperty("recipients")]
    public IList<MailerRecipientInfo> Recipients { get; set; }
}
