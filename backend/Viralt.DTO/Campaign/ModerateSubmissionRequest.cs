using System.Text.Json.Serialization;

namespace Viralt.DTO.Campaign;

/// <summary>Body of <c>POST api/Submission/moderate</c> (gallery submissions; also used by the MCP server).</summary>
public class ModerateSubmissionRequest
{
    [JsonPropertyName("submissionId")]
    public long SubmissionId { get; set; }

    /// <summary>1 approved, 2 rejected.</summary>
    [JsonPropertyName("status")]
    public int Status { get; set; }
}
