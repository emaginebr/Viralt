using Viralt.DTO.Storage;

namespace Viralt.Infra.Interfaces.AppServices;

/// <summary>
/// Image storage in S3 (or compatible) under <c>S3__Prefix</c> (constitution V, skill dotnet-s3).
/// Every key received or returned is relative to the prefix; the database stores only the key.
/// </summary>
public interface IImageAppService
{
    /// <summary>
    /// Detects the image type by its signature (JPEG, PNG, GIF, WEBP), stores it as
    /// <c>{subFolder}/{guid:N}.{ext}</c> with the detected Content-Type and returns the relative key.
    /// </summary>
    /// <exception cref="InvalidImageException">Empty content, SVG or any unsupported type.</exception>
    /// <exception cref="System.ArgumentException">Invalid sub folder (<c>..</c>, <c>\</c>, leading slash).</exception>
    /// <exception cref="S3StorageException">Provider failure.</exception>
    Task<ImageUploadResult> UploadAsync(Stream content, string subFolder, CancellationToken ct = default);

    /// <summary>Deletes the object of the relative key. Idempotent: a missing key is not an error.</summary>
    /// <exception cref="S3StorageException">Provider failure.</exception>
    Task DeleteAsync(string key, CancellationToken ct = default);

    /// <summary>
    /// Public URL of a stored value: relative key → <c>{PublicBaseUrl or AWS base}/{Prefix}{key}</c>;
    /// legacy <c>http(s)://</c> link → the value itself; empty → <c>""</c>. Never throws for an
    /// invalid stored value (returns <c>""</c> and logs a warning); only a missing S3 configuration
    /// throws <see cref="InvalidOperationException"/>.
    /// </summary>
    string GetImageUrl(string keyOrLegacyUrl);

    /// <summary>
    /// Legacy synchronous upload, kept for compatibility. Implemented on top of
    /// <see cref="UploadAsync"/> at the prefix root; <paramref name="fileName"/> is ignored (the
    /// extension comes from the detected type). Returns the relative key.
    /// </summary>
    string UploadFile(Stream stream, string fileName);
}
