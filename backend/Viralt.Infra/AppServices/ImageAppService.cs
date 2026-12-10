using System.Net;
using System.Text.RegularExpressions;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Viralt.DTO.Settings;
using Viralt.DTO.Storage;
using Viralt.Infra.Interfaces.AppServices;

namespace Viralt.Infra.AppServices;

/// <summary>
/// Stores images directly in S3 (or an S3-compatible provider) under <c>S3__Prefix</c>, following
/// the dotnet-s3 skill inside the existing service (feature 007, research R1, R6):
/// <list type="bullet">
/// <item>type detected by the file signature (JPEG, PNG, GIF, WEBP); extension and Content-Type come
/// from the detected type, never from the client;</item>
/// <item>unique key <c>{subFolder}/{guid:N}.{ext}</c>, relative to the prefix, which never escapes it;</item>
/// <item>idempotent delete and provider errors mapped to <see cref="S3StorageException"/>;</item>
/// <item>configuration validated on first use (<see cref="S3Setting.Validate"/>), not at startup.</item>
/// </list>
/// Public images (campaign images, user avatars and the legacy <see cref="UploadFile"/>) are stored
/// with <see cref="S3CannedACL.PublicRead"/>, so the URL from <see cref="GetImageUrl"/> is readable
/// without a bucket policy (the bucket has none, and the Spaces key can set object ACLs but not bucket
/// policies). Participant files of the moderated entries (feature 009) are stored with
/// <see cref="S3CannedACL.Private"/> and read only through <see cref="OpenReadAsync"/>.
/// </summary>
public partial class ImageAppService : IImageAppService
{
    /// <summary>Bytes needed to recognise every supported signature (RIFF....WEBP).</summary>
    private const int SIGNATURE_LENGTH = 12;

    private readonly IAmazonS3 _s3Client;
    private readonly S3Setting _setting;
    private readonly ILogger<ImageAppService> _logger;

    public ImageAppService(IAmazonS3 s3Client, IOptions<S3Setting> options, ILogger<ImageAppService> logger = null)
    {
        _s3Client = s3Client;
        _setting = options.Value;
        _logger = logger ?? NullLogger<ImageAppService>.Instance;
    }

    public async Task<ImageUploadResult> UploadAsync(Stream content, string subFolder, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        var folder = NormalizeSubFolder(subFolder);

        // Non-seekable streams are buffered (images are capped at 5 MB by the API) so the
        // signature can be read and the SDK knows the content length.
        var body = content;
        if (!content.CanSeek)
        {
            var buffer = new MemoryStream();
            await content.CopyToAsync(buffer, ct);
            buffer.Position = 0;
            body = buffer;
        }

        var start = body.Position;
        var size = body.Length - start;
        if (size <= 0)
            throw new InvalidImageException();

        var header = new byte[SIGNATURE_LENGTH];
        var read = await ReadHeaderAsync(body, header, ct);
        body.Position = start;

        var type = DetectImageType(header.AsSpan(0, read)) ?? throw new InvalidImageException();

        EnsureConfigured();

        var name = $"{Guid.NewGuid():N}.{type.Extension}";
        var key = string.IsNullOrEmpty(folder) ? name : $"{folder}/{name}";
        var request = new PutObjectRequest
        {
            BucketName = _setting.BucketName.Trim(),
            Key = ToFullKey(key),
            InputStream = body,
            ContentType = type.ContentType,
            // Public images are served straight from the bucket URL (GetImageUrl); the bucket has no
            // policy, so the object itself must be publicly readable.
            CannedACL = S3CannedACL.PublicRead,
            // The stream belongs to the caller (or is our own buffer, disposed below).
            AutoCloseStream = false
        };

        try
        {
            await ExecuteAsync(() => _s3Client.PutObjectAsync(request, ct), key, ct);
        }
        catch (S3StorageException ex)
        {
            // The API answers 502 with a generic message, so the cause is logged here.
            _logger.LogError(ex, "S3: failed to store image {Key} ({ErrorCode})", request.Key, ex.ErrorCode);
            throw;
        }
        finally
        {
            if (!ReferenceEquals(body, content))
                await body.DisposeAsync();
        }

        _logger.LogInformation("S3: image {Key} stored ({ContentType}, {Size} bytes)", request.Key, type.ContentType, size);

        return new ImageUploadResult
        {
            Key = key,
            ContentType = type.ContentType,
            Size = size
        };
    }

    public async Task<ImageUploadResult> UploadSubmissionAsync(Stream content, string subFolder, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        var folder = NormalizeSubFolder(subFolder);

        // Non-seekable streams are buffered up to the limit (+1 byte to detect an oversized file).
        var body = content;
        if (!content.CanSeek)
        {
            var buffer = new MemoryStream();
            await CopyLimitedAsync(content, buffer, SubmissionFileRules.MAX_BYTES + 1, ct);
            buffer.Position = 0;
            body = buffer;
        }

        try
        {
            var start = body.Position;
            var size = body.Length - start;
            if (size <= 0)
                throw new InvalidSubmissionFileException(tooLarge: false);
            if (size > SubmissionFileRules.MAX_BYTES)
                throw new InvalidSubmissionFileException(tooLarge: true);

            var header = new byte[SIGNATURE_LENGTH];
            var read = await ReadHeaderAsync(body, header, ct);
            body.Position = start;

            var type = DetectSubmissionType(header, read)
                ?? throw new InvalidSubmissionFileException(tooLarge: false);

            EnsureConfigured();

            var name = $"{Guid.NewGuid():N}.{type.Extension}";
            var key = string.IsNullOrEmpty(folder) ? name : $"{folder}/{name}";
            var request = new PutObjectRequest
            {
                BucketName = _setting.BucketName.Trim(),
                Key = ToFullKey(key),
                InputStream = body,
                ContentType = type.ContentType,
                // Participant files may hold personal data: never publicly readable (research R3).
                CannedACL = S3CannedACL.Private,
                AutoCloseStream = false
            };

            try
            {
                await ExecuteAsync(() => _s3Client.PutObjectAsync(request, ct), key, ct);
            }
            catch (S3StorageException ex)
            {
                _logger.LogError(ex, "S3: failed to store submission {Key} ({ErrorCode})", request.Key, ex.ErrorCode);
                throw;
            }

            _logger.LogInformation("S3: submission {Key} stored privately ({ContentType}, {Size} bytes)", request.Key, type.ContentType, size);

            return new ImageUploadResult
            {
                Key = key,
                ContentType = type.ContentType,
                Size = size
            };
        }
        finally
        {
            if (!ReferenceEquals(body, content))
                await body.DisposeAsync();
        }
    }

    public async Task<StoredFileResult> OpenReadAsync(string key, CancellationToken ct = default)
    {
        var relativeKey = NormalizeKey(key);
        EnsureConfigured();

        var request = new GetObjectRequest
        {
            BucketName = _setting.BucketName.Trim(),
            Key = ToFullKey(relativeKey)
        };

        try
        {
            using var response = await ExecuteAsync(() => _s3Client.GetObjectAsync(request, ct), relativeKey, ct);
            // Buffered (files are capped at 10 MB) so the provider connection is released here and
            // provider errors surface before the API starts writing the answer.
            var content = new MemoryStream();
            await response.ResponseStream.CopyToAsync(content, ct);
            content.Position = 0;
            return new StoredFileResult
            {
                Content = content,
                ContentType = response.Headers?.ContentType ?? string.Empty,
                Length = content.Length
            };
        }
        catch (S3StorageException ex)
        {
            _logger.LogError(ex, "S3: failed to read {Key} ({ErrorCode})", request.Key, ex.ErrorCode);
            throw;
        }
    }

    public async Task DeleteAsync(string key, CancellationToken ct = default)
    {
        // Nothing stored: deleting "nothing" is a no-op (idempotent).
        if (string.IsNullOrWhiteSpace(key))
            return;

        var relativeKey = NormalizeKey(key);
        EnsureConfigured();

        var fullKey = ToFullKey(relativeKey);
        try
        {
            await ExecuteAsync(() => _s3Client.DeleteObjectAsync(_setting.BucketName.Trim(), fullKey, ct), relativeKey, ct);
        }
        catch (S3StorageException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            // Some providers answer 404 for a missing key; a missing key is not an error.
            return;
        }
        catch (S3StorageException ex)
        {
            _logger.LogError(ex, "S3: failed to delete image {Key} ({ErrorCode})", fullKey, ex.ErrorCode);
            throw;
        }

        _logger.LogInformation("S3: image {Key} deleted", fullKey);
    }

    public string GetImageUrl(string keyOrLegacyUrl)
    {
        if (string.IsNullOrWhiteSpace(keyOrLegacyUrl))
            return string.Empty;

        var value = keyOrLegacyUrl.Trim();
        if (IsLegacyUrl(value))
            return value;

        // Tolerant read: an invalid stored value must not break the page (strict validation
        // happens on save, CampaignImageRules, and on upload/delete).
        string fullKey;
        try
        {
            fullKey = ToFullKey(NormalizeKey(value));
        }
        catch (ArgumentException)
        {
            _logger.LogWarning("S3: stored image value {Value} is neither a valid key nor an http(s) link; no URL returned", value);
            return string.Empty;
        }

        var escaped = string.Join('/', fullKey.Split('/').Select(Uri.EscapeDataString));
        return $"{PublicBase()}/{escaped}";
    }

    public string UploadFile(Stream stream, string fileName)
    {
        // Legacy synchronous contract (avatar); the stored name comes from the detected type.
        return UploadAsync(stream, string.Empty).GetAwaiter().GetResult().Key;
    }

    // ---------- type detection ----------

    private sealed record ImageType(string Extension, string ContentType);

    private static readonly ImageType JPEG = new("jpg", "image/jpeg");
    private static readonly ImageType PNG = new("png", "image/png");
    private static readonly ImageType GIF = new("gif", "image/gif");
    private static readonly ImageType WEBP = new("webp", "image/webp");

    private static readonly ImageType PDF = new("pdf", "application/pdf");

    private static readonly byte[] PNG_SIGNATURE = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

    /// <summary>Images plus PDF, accepted only for participant submissions.</summary>
    private static ImageType DetectSubmissionType(byte[] header, int length)
    {
        var span = header.AsSpan(0, length);
        return DetectImageType(span) ?? DetectDocumentType(span);
    }

    /// <summary>PDF (<c>%PDF-</c>), accepted only for participant submissions.</summary>
    private static ImageType DetectDocumentType(ReadOnlySpan<byte> h) =>
        h.Length >= 5 && h[..5].SequenceEqual("%PDF-"u8) ? PDF : null;

    /// <summary>Copies at most <paramref name="limit"/> bytes (enough to detect an oversized file).</summary>
    private static async Task CopyLimitedAsync(Stream source, Stream destination, long limit, CancellationToken ct)
    {
        var buffer = new byte[81920];
        long total = 0;
        while (total < limit)
        {
            var toRead = (int)Math.Min(buffer.Length, limit - total);
            var read = await source.ReadAsync(buffer.AsMemory(0, toRead), ct);
            if (read == 0) break;
            await destination.WriteAsync(buffer.AsMemory(0, read), ct);
            total += read;
        }
    }

    /// <summary>Recognises JPEG, PNG, GIF87a/89a and RIFF/WEBP; anything else (SVG included) is null.</summary>
    private static ImageType DetectImageType(ReadOnlySpan<byte> h)
    {
        if (h.Length >= 3 && h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF)
            return JPEG;
        if (h.Length >= PNG_SIGNATURE.Length && h[..PNG_SIGNATURE.Length].SequenceEqual(PNG_SIGNATURE))
            return PNG;
        if (h.Length >= 6 && h[..4].SequenceEqual("GIF8"u8) && (h[4] == (byte)'7' || h[4] == (byte)'9') && h[5] == (byte)'a')
            return GIF;
        if (h.Length >= 12 && h[..4].SequenceEqual("RIFF"u8) && h[8..12].SequenceEqual("WEBP"u8))
            return WEBP;
        return null;
    }

    private static async Task<int> ReadHeaderAsync(Stream stream, byte[] header, CancellationToken ct)
    {
        var total = 0;
        while (total < header.Length)
        {
            var read = await stream.ReadAsync(header.AsMemory(total, header.Length - total), ct);
            if (read == 0) break;
            total += read;
        }
        return total;
    }

    // ---------- keys and URLs ----------

    private static bool IsLegacyUrl(string value) =>
        value.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
        || value.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

    /// <summary>"" (prefix root) or segments like <c>campaigns/42</c>; refuses traversal.</summary>
    private static string NormalizeSubFolder(string subFolder)
    {
        if (string.IsNullOrWhiteSpace(subFolder))
            return string.Empty;

        var value = subFolder.Trim().TrimEnd('/');
        if (value.Length == 0)
            return string.Empty;

        return NormalizeKey(value, nameof(subFolder));
    }

    /// <summary>
    /// Validates a key relative to the prefix: no <c>\</c>, no leading slash, no empty, <c>.</c> or
    /// <c>..</c> segment, no control characters, no URL scheme. The key is never rewritten.
    /// </summary>
    private static string NormalizeKey(string key, string paramName = "key")
    {
        if (string.IsNullOrWhiteSpace(key))
            throw new ArgumentException("Chave do arquivo não informada.", paramName);

        var value = key.Trim();
        var invalid = value.Contains('\\')
            || value.StartsWith('/')
            || value.Contains("://", StringComparison.Ordinal)
            || value.Any(char.IsControl)
            || value.Split('/').Any(s => !SafeSegment().IsMatch(s));
        if (invalid)
            throw new ArgumentException($"Chave inválida: '{key}'.", paramName);

        return value;
    }

    /// <summary>Builds <c>Prefix + key</c> and checks the result is still inside the prefix.</summary>
    private string ToFullKey(string relativeKey)
    {
        var prefix = _setting.NormalizedPrefix;
        var fullKey = prefix + relativeKey;
        var segments = fullKey.Split('/');
        if (!fullKey.StartsWith(prefix, StringComparison.Ordinal) || segments.Any(s => s is "" or "." or ".."))
            throw new ArgumentException($"Chave inválida: '{relativeKey}'.", nameof(relativeKey));
        return fullKey;
    }

    /// <summary>PublicBaseUrl; else path-style ServiceUrl (MinIO/compatible); else the AWS default.</summary>
    private string PublicBase()
    {
        if (!string.IsNullOrWhiteSpace(_setting.PublicBaseUrl))
            return _setting.PublicBaseUrl.Trim().TrimEnd('/');

        if (string.IsNullOrWhiteSpace(_setting.BucketName))
            throw new InvalidOperationException("S3__BucketName não configurado");

        if (!string.IsNullOrWhiteSpace(_setting.ServiceUrl))
            return $"{_setting.ServiceUrl.Trim().TrimEnd('/')}/{_setting.BucketName.Trim()}";

        if (string.IsNullOrWhiteSpace(_setting.Region))
            throw new InvalidOperationException("S3__Region não configurado (ou informe S3__PublicBaseUrl)");

        return $"https://{_setting.BucketName.Trim()}.s3.{_setting.Region.Trim()}.amazonaws.com";
    }

    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9_.-]*$")]
    private static partial Regex SafeSegment();

    // ---------- configuration and errors ----------

    /// <summary>First-use validation (constitution: missing S3 configuration fails on first use).</summary>
    private void EnsureConfigured()
    {
        var errors = _setting.Validate().ToList();
        if (errors.Count > 0)
            throw new InvalidOperationException("Configuração do S3 inválida: " + string.Join(" ", errors));
    }

    private static async Task<T> ExecuteAsync<T>(Func<Task<T>> action, string key, CancellationToken ct)
    {
        try
        {
            return await action();
        }
        catch (AmazonS3Exception ex)
        {
            throw Map(ex, key);
        }
        catch (AmazonServiceException ex)
        {
            throw new S3StorageException($"S3: HTTP {(int)ex.StatusCode} {ex.ErrorCode} {ex.Message}".Trim(), ex.StatusCode, ex.ErrorCode, ex);
        }
        catch (AmazonClientException ex)
        {
            throw new S3StorageException($"S3: falha do cliente ({ex.Message})", inner: ex);
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new S3StorageException("S3: tempo esgotado ao acessar o armazenamento.", inner: ex);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            throw new S3StorageException($"S3 indisponível: {ex.Message}", inner: ex);
        }
    }

    private static S3StorageException Map(AmazonS3Exception ex, string key) => ex.ErrorCode switch
    {
        "NoSuchBucket" => new("S3: bucket não encontrado (NoSuchBucket); verifique S3__BucketName e S3__ServiceUrl.", ex.StatusCode, ex.ErrorCode, ex),
        "InvalidAccessKeyId" or "SignatureDoesNotMatch" =>
            new($"S3: credenciais inválidas ({ex.ErrorCode}); verifique VIRALT_S3_ACCESS_KEY/VIRALT_S3_SECRET_KEY e S3__Region.", ex.StatusCode, ex.ErrorCode, ex),
        "AccessDenied" => new("S3: acesso negado (AccessDenied); verifique as permissões da chave no bucket/prefixo.", ex.StatusCode, ex.ErrorCode, ex),
        "NoSuchKey" => new($"S3: arquivo '{key}' não encontrado (NoSuchKey).", ex.StatusCode, ex.ErrorCode, ex),
        _ => new($"S3: HTTP {(int)ex.StatusCode} {ex.ErrorCode} {ex.Message}".Trim(), ex.StatusCode, ex.ErrorCode, ex)
    };
}
