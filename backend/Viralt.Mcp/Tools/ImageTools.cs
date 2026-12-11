using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Viralt.Mcp.Api;

namespace Viralt.Mcp.Tools;

/// <summary>Campaign image upload (feature 007: upload only, never a pasted link; research R7).</summary>
[McpServerToolType]
public sealed class ImageTools : ToolBase
{
    /// <summary>Same limit as <c>ImageController.MAX_IMAGE_BYTES</c>.</summary>
    public const int MAX_IMAGE_BYTES = 5 * 1024 * 1024;

    public ImageTools(ViraltApiClient api, ILogger<ImageTools> logger) : base(api, logger)
    {
    }

    [McpServerTool(Name = "image_upload_campaign", Title = "Upload campaign image", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Uploads an image (JPG, PNG, GIF or WEBP, up to 5 MB; the type is detected from the content, SVG is refused) for a brand logo, a campaign cover, " +
                 "background or a prize. Returns { key, url }: save the key in logoImage (brand_create/brand_update: the logo belongs to the brand), topImage/bgImage (campaign_update) or image (prize_create/prize_update). " +
                 "External image links are not accepted: send the file content. For a brand of a team the account belongs to, pass brandId: " +
                 "the image is stored for the brand owner (needs write access on the brand: reader → ACCESS_WRITE_REQUIRED). Without brandId the " +
                 "image is usable only in the account's own brands and campaigns.")]
    public Task<CallToolResult> ImageUploadCampaign(
        [Description("File name with extension, e.g. \"cover.png\".")] string fileName,
        [Description("File content in base64 (a data URL such as data:image/png;base64,... is also accepted). At most 5 MB once decoded.")] string contentBase64,
        [Description("Optional brand id (from brand_list) the image is for; required for brands of a team (owner other than the account).")] long? brandId = null,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequireText(fileName, nameof(fileName));
        RequireText(contentBase64, nameof(contentBase64));
        if (brandId.HasValue)
            RequirePositive(brandId.Value, nameof(brandId));

        var bytes = DecodeBase64(contentBase64, MAX_IMAGE_BYTES);
        var name = SafeFileName(fileName);
        var uploaded = await Api.PostMultipartAsync(ApiRoutes.IMAGE_CAMPAIGN, "file", name, bytes,
            ContentTypeOf(name), cancellationToken,
            brandId.HasValue ? new Dictionary<string, string> { ["brandId"] = brandId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) } : null);
        return ToolResults.Ok(uploaded, $"Image uploaded: key {uploaded?["key"]} (use this key in the campaign or prize).");
    });

    /// <summary>Base64 (or data URL) → bytes, refused above <paramref name="maxBytes"/> or when invalid.</summary>
    internal static byte[] DecodeBase64(string content, int maxBytes)
    {
        var text = content.Trim();
        var comma = text.IndexOf(',');
        if (text.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && comma > 0)
            text = text[(comma + 1)..];
        text = string.Concat(text.Where(c => !char.IsWhiteSpace(c)));

        // Rough upper bound before decoding: 4 base64 chars per 3 bytes.
        if ((long)text.Length * 3 / 4 > maxBytes + 3)
            throw new ViraltApiException(ApiErrorCodes.FILE_TOO_LARGE, $"A imagem deve ter no máximo {maxBytes / (1024 * 1024)} MB");

        var buffer = new byte[text.Length * 3 / 4 + 3];
        if (!Convert.TryFromBase64String(text, buffer, out var written))
            throw ViraltApiException.InvalidArgument("contentBase64 is not valid base64.");
        if (written == 0)
            throw ViraltApiException.InvalidArgument("contentBase64 is empty.");
        if (written > maxBytes)
            throw new ViraltApiException(ApiErrorCodes.FILE_TOO_LARGE, $"A imagem deve ter no máximo {maxBytes / (1024 * 1024)} MB");

        return buffer.AsSpan(0, written).ToArray();
    }

    private static string SafeFileName(string fileName)
    {
        var name = Path.GetFileName(fileName.Replace('\\', '/')).Trim();
        return string.IsNullOrEmpty(name) ? "image" : name;
    }

    /// <summary>Declared type by extension; the API detects the real type from the file signature anyway.</summary>
    private static string ContentTypeOf(string fileName) => Path.GetExtension(fileName).ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png" => "image/png",
        ".gif" => "image/gif",
        ".webp" => "image/webp",
        _ => "application/octet-stream"
    };
}
