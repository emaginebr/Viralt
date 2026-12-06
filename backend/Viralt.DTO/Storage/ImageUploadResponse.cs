using System.Text.Json.Serialization;
using Viralt.DTO.Domain;

namespace Viralt.DTO.Storage;

/// <summary>
/// Answer of <c>POST /api/image/campaign</c>: <c>{ sucesso, key, url }</c>. The client stores
/// <see cref="Key"/> in the campaign/prize and displays <see cref="Url"/>.
/// </summary>
public class ImageUploadResponse : StatusResult
{
    /// <summary>Key relative to the S3 prefix, e.g. <c>campaigns/42/3f2a...c1.webp</c>.</summary>
    [JsonPropertyName("key")]
    public string Key { get; set; }

    /// <summary>Public URL of the stored image.</summary>
    [JsonPropertyName("url")]
    public string Url { get; set; }
}
