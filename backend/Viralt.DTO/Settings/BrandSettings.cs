namespace Viralt.DTO.Settings
{
    /// <summary>Brand limit of every account (section <c>Brands</c>, env var <c>Brands__MaxPerUser</c>, feature 014).</summary>
    public class BrandSettings
    {
        public const string SECTION = "Brands";

        public const int DEFAULT_MAX_PER_USER = 10;

        /// <summary>Maximum brands per organizer (default 10). Values ≤ 0 fall back to the default.</summary>
        public int MaxPerUser { get; set; } = DEFAULT_MAX_PER_USER;
    }
}
