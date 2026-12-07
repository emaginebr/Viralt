using System;

namespace Viralt.DTO.Storage;

/// <summary>
/// Participant files of the moderated entries (upload file 5, manual purchase 16; feature 009,
/// research R3/R4): JPG, PNG, WEBP, GIF or PDF detected by the signature, up to 10 MB, stored with
/// a private ACL under <c>submissions/{campaignId}/{guid}.{ext}</c>.
/// </summary>
public static class SubmissionFileRules
{
    public const long MAX_BYTES = 10 * 1024 * 1024;

    /// <summary>Request limit of <c>submit-entry</c> (file + form fields): 11 MB.</summary>
    public const long MAX_REQUEST_BYTES = 11 * 1024 * 1024;

    public const string FOLDER = "submissions";

    /// <summary>Sub folder (relative to the S3 prefix) of a campaign's submissions.</summary>
    public static string FolderFor(long campaignId) => $"{FOLDER}/{campaignId}";
}

/// <summary>
/// The uploaded participant file is not accepted: unsupported type (detected by the signature) or
/// larger than <see cref="SubmissionFileRules.MAX_BYTES"/>.
/// </summary>
public class InvalidSubmissionFileException : Exception
{
    public const string INVALID_TYPE_MESSAGE = "Formato de arquivo não suportado (use JPG, PNG, WEBP, GIF ou PDF)";
    public const string TOO_LARGE_MESSAGE = "O arquivo deve ter no máximo 10 MB";

    /// <summary>True when refused by size; false when refused by type.</summary>
    public bool TooLarge { get; }

    public InvalidSubmissionFileException(bool tooLarge)
        : base(tooLarge ? TOO_LARGE_MESSAGE : INVALID_TYPE_MESSAGE)
    {
        TooLarge = tooLarge;
    }
}
