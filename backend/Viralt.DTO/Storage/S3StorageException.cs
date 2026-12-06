using System;
using System.Net;

namespace Viralt.DTO.Storage;

/// <summary>
/// Failure of the storage provider (S3 or compatible). The message never carries credentials.
/// The API maps it to 502 with a generic message.
/// </summary>
public class S3StorageException : Exception
{
    public HttpStatusCode? StatusCode { get; }
    public string ErrorCode { get; }

    public S3StorageException(string message, HttpStatusCode? statusCode = null, string errorCode = null,
        Exception inner = null) : base(message, inner)
    {
        StatusCode = statusCode;
        ErrorCode = errorCode;
    }

    /// <summary>True for network failures, throttling (429) and 5xx answers.</summary>
    public bool IsTransient => StatusCode is null || (int)StatusCode >= 500 || (int)StatusCode == 429;
}
