using System;
using System.Text.Json.Serialization;

namespace Viralt.DTO.Campaign
{
    public class CampaignEntryInfo
    {
        [JsonPropertyName("clientEntryId")]
        public long ClientEntryId { get; set; }

        [JsonPropertyName("clientId")]
        public long ClientId { get; set; }

        [JsonPropertyName("entryId")]
        public long EntryId { get; set; }

        [JsonPropertyName("status")]
        public int Status { get; set; }

        [JsonPropertyName("entryValue")]
        public string EntryValue { get; set; }

        [JsonPropertyName("unlockAfterPoints")]
        public int UnlockAfterPoints { get; set; }

        /// <summary>Instagram tag friends (55, feature 011): minimum friends to tag (1–5).</summary>
        [JsonPropertyName("minMentions")]
        public int? MinMentions { get; set; }
    }
}