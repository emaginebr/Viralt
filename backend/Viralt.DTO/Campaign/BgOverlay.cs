namespace Viralt.DTO.Campaign;

/// <summary>
/// Strength of the overlay over the campaign background image (feature 007, data-model §3).
/// Persisted as smallint in <c>campaigns.bg_overlay</c> and serialized as a number; values are fixed.
/// </summary>
public enum BgOverlay
{
    None = 0,
    Light = 1,
    /// <summary>Default.</summary>
    Medium = 2,
    Strong = 3
}
