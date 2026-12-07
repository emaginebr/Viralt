using System;
using System.Collections.Generic;
using System.Net;

namespace Viralt.DTO.MailerSend;

/// <summary>
/// Any failure of the MailerSend integration (skill dotnet-mailersend): missing token, 401/403/422/429,
/// 5xx, timeout or every recipient suppressed. Never carries the token nor the e-mail body.
/// </summary>
public class MailerSendException : Exception
{
    public HttpStatusCode? StatusCode { get; }
    /// <summary>Seconds to wait before trying again (429).</summary>
    public int? RetryAfterSeconds { get; }
    public IReadOnlyDictionary<string, IList<string>> Errors { get; }

    public MailerSendException(string message, HttpStatusCode? statusCode = null, int? retryAfterSeconds = null,
        IReadOnlyDictionary<string, IList<string>> errors = null, Exception inner = null)
        : base(message, inner)
    {
        StatusCode = statusCode;
        RetryAfterSeconds = retryAfterSeconds;
        Errors = errors ?? new Dictionary<string, IList<string>>();
    }

    /// <summary>429, 5xx and network failures: may succeed later (retry only in background).</summary>
    public bool IsTransient => StatusCode is null || StatusCode == (HttpStatusCode)429 || (int)StatusCode >= 500;
}
