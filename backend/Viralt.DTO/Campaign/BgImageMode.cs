namespace Viralt.DTO.Campaign;

/// <summary>
/// How the campaign background image is painted (feature 007, data-model §3). Persisted as
/// smallint in <c>campaigns.bg_image_mode</c> and serialized as a number; values are fixed.
/// </summary>
public enum BgImageMode
{
    /// <summary>Covers the whole area (<c>background-size: cover</c>). Default.</summary>
    Cover = 1,
    /// <summary>Repeats at the natural size (mosaic).</summary>
    Tile = 2,
    /// <summary>Fixed while scrolling (falls back to scroll on touch devices).</summary>
    Fixed = 3
}
