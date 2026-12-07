using System.Text.Json;
using Viralt.DTO.Campaign;

namespace Viralt.Domain.Utils;

/// <summary>
/// (De)serialization of the <c>jsonb</c> columns of feature 009 (research R8):
/// <c>campaign_entries.survey_data</c> (<see cref="EntrySurveyInfo"/>) and
/// <c>client_entries.answer_data</c> (<see cref="EntrySurveyAnswerSnapshot"/> list). The JSON names
/// come from the DTO attributes (camelCase). Reading is tolerant: invalid JSON becomes null.
/// </summary>
public static class EntryJson
{
    private static readonly JsonSerializerOptions OPTIONS = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static string SerializeSurvey(EntrySurveyInfo survey) =>
        survey == null ? null : JsonSerializer.Serialize(survey, OPTIONS);

    public static EntrySurveyInfo ParseSurvey(string json) => Parse<EntrySurveyInfo>(json);

    public static string SerializeAnswers(IReadOnlyList<EntrySurveyAnswerSnapshot> answers) =>
        answers == null ? null : JsonSerializer.Serialize(answers, OPTIONS);

    public static List<EntrySurveyAnswerSnapshot> ParseAnswers(string json) => Parse<List<EntrySurveyAnswerSnapshot>>(json);

    private static T Parse<T>(string json) where T : class
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;
        try
        {
            return JsonSerializer.Deserialize<T>(json, OPTIONS);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
