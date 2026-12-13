using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;

namespace Viralt.DTO.Asaas;

/// <summary>
/// Failure of a call to the payment provider (skill <c>dotnet-asaas</c>). The message is technical and
/// internal: it never reaches the user (the business services answer with the fixed messages of
/// <c>BillingMessages</c>). It never carries the API key, card data nor the request body.
/// </summary>
public class AsaasException : Exception
{
    public HttpStatusCode? StatusCode { get; }

    /// <summary>Error codes returned by the provider (e.g. <c>invalid_creditCard</c>).</summary>
    public IReadOnlyList<string> ErrorCodes { get; }

    public AsaasException(string message, HttpStatusCode? statusCode = null,
        IReadOnlyList<string> errorCodes = null, Exception inner = null)
        : base(message, inner)
    {
        StatusCode = statusCode;
        ErrorCodes = errorCodes ?? Array.Empty<string>();
    }

    /// <summary>Network failure, timeout, 429 or 5xx: try again later.</summary>
    public bool IsTransient => StatusCode is null || StatusCode == (HttpStatusCode)429 || (int)StatusCode >= 500;

    /// <summary>401/403: wrong key or environment.</summary>
    public bool IsMisconfigured => StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden;

    public bool IsNotFound => StatusCode == HttpStatusCode.NotFound;

    public bool IsBadRequest => StatusCode == HttpStatusCode.BadRequest;

    /// <summary>400 <c>invalid_creditCard</c>: card refused by the issuer.</summary>
    public bool IsCardRefused => IsBadRequest
        && ErrorCodes.Any(c => string.Equals(c, AsaasErrorCodes.INVALID_CREDIT_CARD, StringComparison.OrdinalIgnoreCase));
}
