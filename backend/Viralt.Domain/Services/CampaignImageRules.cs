using System.Text.RegularExpressions;
using Viralt.Domain.Exceptions;

namespace Viralt.Domain.Services;

/// <summary>
/// Rules for the image values of a campaign and its prizes (feature 007, data-model §4, research
/// R2/R4). A stored value is a platform key <c>campaigns/{userId}/{32 hex}.{jpg|png|gif|webp}</c>
/// (relative to <c>S3__Prefix</c>), a legacy <c>http(s)</c> link or empty.
/// <list type="table">
/// <item><term>"" or null</term><description>accepted (clears the field)</description></item>
/// <item><term>equal to the stored value</term><description>accepted (kept, legacy links included)</description></item>
/// <item><term>key of the current user</term><description>accepted</description></item>
/// <item><term>any other key or new http(s) link</term><description>400 <see cref="INVALID_IMAGE"/></description></item>
/// </list>
/// </summary>
public static partial class CampaignImageRules
{
    public const string INVALID_IMAGE = "Imagem inválida: envie um arquivo";

    /// <summary>Root folder of campaign images under the prefix.</summary>
    public const string CAMPAIGNS_FOLDER = "campaigns";

    /// <summary>Upload sub folder of the organizer: <c>campaigns/{userId}</c>.</summary>
    public static string FolderFor(long userId) => $"{CAMPAIGNS_FOLDER}/{userId}";

    /// <summary>True when the value is a campaign image key created by the platform (any owner).</summary>
    public static bool IsPlatformKey(string value) =>
        !string.IsNullOrEmpty(value) && PlatformKey().IsMatch(value);

    /// <summary>True when the value is a platform key inside <c>campaigns/{userId}/</c>.</summary>
    public static bool IsOwnedBy(string value, long userId)
    {
        if (userId <= 0 || !IsPlatformKey(value))
            return false;
        return value.StartsWith(FolderFor(userId) + "/", StringComparison.Ordinal);
    }

    /// <summary>Applies data-model §4 without throwing.</summary>
    public static bool IsValidIncoming(string newValue, string currentValue, long userId)
    {
        if (string.IsNullOrWhiteSpace(newValue))
            return true;
        if (!string.IsNullOrWhiteSpace(currentValue) && string.Equals(newValue, currentValue, StringComparison.Ordinal))
            return true;
        return IsOwnedBy(newValue, userId);
    }

    /// <summary>
    /// Applies data-model §4 to an incoming image value.
    /// </summary>
    /// <exception cref="DomainValidationException">Message <see cref="INVALID_IMAGE"/> (HTTP 400).</exception>
    public static void ValidateIncoming(string newValue, string currentValue, long userId)
    {
        if (!IsValidIncoming(newValue, currentValue, userId))
            throw new DomainValidationException(INVALID_IMAGE, new[] { INVALID_IMAGE });
    }

    // campaigns/{positive userId}/{guid:N}.{ext}; guid:N is lowercase hex.
    [GeneratedRegex(@"^campaigns/[1-9][0-9]{0,18}/[0-9a-f]{32}\.(jpg|png|gif|webp)\z", RegexOptions.CultureInvariant)]
    private static partial Regex PlatformKey();
}
