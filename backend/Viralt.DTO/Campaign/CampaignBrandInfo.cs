using System.Text.Json.Serialization;

namespace Viralt.DTO.Campaign;

/// <summary>
/// Summary of the brand of a campaign in the organizer reads (<c>GET api/Campaign/get/{id}</c>,
/// feature 014, contracts/api-brands.md).
/// </summary>
public class CampaignBrandInfo
{
    [JsonPropertyName("brandId")]
    public long BrandId { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; }

    /// <summary>Public URL of the brand logo, or null.</summary>
    [JsonPropertyName("logoImageUrl")]
    public string LogoImageUrl { get; set; }
}
