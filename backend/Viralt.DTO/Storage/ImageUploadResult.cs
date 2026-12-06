namespace Viralt.DTO.Storage;

/// <summary>
/// Result of <c>IImageAppService.UploadAsync</c>. <see cref="Key"/> is relative to the S3 prefix
/// (<c>S3__Prefix</c>) and is the value persisted in the database; the URL is resolved on read.
/// </summary>
public class ImageUploadResult
{
    /// <summary>Key relative to the prefix, e.g. <c>campaigns/42/3f2a...c1.webp</c>.</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>Content-Type of the detected image type (never the one sent by the client).</summary>
    public string ContentType { get; set; } = string.Empty;

    /// <summary>Size in bytes of the stored object.</summary>
    public long Size { get; set; }
}
