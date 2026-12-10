using System.ComponentModel;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Viralt.Mcp.Api;

namespace Viralt.Mcp.Tools;

/// <summary>Custom registration fields of a campaign (read through <c>campaign_get</c> → <c>campaignFields</c>).</summary>
[McpServerToolType]
public sealed class FieldTools : ToolBase
{
    public FieldTools(ViraltApiClient api, ILogger<FieldTools> logger) : base(api, logger)
    {
    }

    [McpServerTool(Name = "field_create", Title = "Create registration field", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Adds a custom registration field to a campaign (extra question of the registration form). The current fields are listed by campaign_get (campaignFields). Returns the saved field.")]
    public Task<CallToolResult> FieldCreate(
        [Description("Campaign id (from campaigns_list).")] long campaignId,
        [Description("Field label shown in the registration form, e.g. \"City\".")] string title,
        [Description("Field type code stored by the API (integer, as used by the panel); e.g. 1.")] int fieldType,
        [Description("Whether the participant must fill it (default false).")] bool required = false,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(campaignId, nameof(campaignId));
        RequireText(title, nameof(title));

        var body = new JsonObject
        {
            ["fieldId"] = 0,
            ["campaignId"] = campaignId,
            ["fieldType"] = fieldType,
            ["title"] = title.Trim(),
            ["required"] = required
        };
        var saved = await Api.PostJsonAsync(ApiRoutes.FIELD_INSERT, body, cancellationToken);
        return ToolResults.Ok(saved, $"Registration field {saved?["fieldId"]} \"{saved?["title"]}\" added to campaign {campaignId}.");
    });

    [McpServerTool(Name = "field_update", Title = "Update registration field", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Changes a registration field (patch): send only what changes; the tool reads the current field and saves it whole.")]
    public Task<CallToolResult> FieldUpdate(
        [Description("Campaign id the field belongs to (from campaigns_list).")] long campaignId,
        [Description("Field id (from campaign_get → campaignFields).")] long fieldId,
        [Description("New label (optional).")] string? title = null,
        [Description("New field type code (optional).")] int? fieldType = null,
        [Description("New required flag (optional).")] bool? required = null,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(campaignId, nameof(campaignId));
        RequirePositive(fieldId, nameof(fieldId));
        var patch = new JsonObject();
        if (title != null) patch["title"] = title.Trim();
        if (fieldType.HasValue) patch["fieldType"] = fieldType.Value;
        if (required.HasValue) patch["required"] = required.Value;
        if (patch.Count == 0)
            throw ViraltApiException.InvalidArgument("Inform at least one of title, fieldType or required.");

        var data = await Api.GraphQLAsync(GraphQLQueries.CAMPAIGN_FIELDS_BY_CAMPAIGN,
            new Dictionary<string, object?> { ["id"] = campaignId }, cancellationToken);
        var campaign = FirstOrNotFound(data, "campaignById", "Campanha não encontrada (ou não pertence a esta conta).");
        var current = (campaign["campaignFields"] as JsonArray)?.OfType<JsonObject>()
            .FirstOrDefault(f => f["fieldId"]?.GetValue<long>() == fieldId)
            ?? throw ViraltApiException.NotFound("Campo de cadastro não encontrado nesta campanha.");

        var body = JsonPatch.Apply((JsonObject)current.DeepClone(), patch);
        body["fieldId"] = fieldId;
        body["campaignId"] = campaignId;

        var saved = await Api.PostJsonAsync(ApiRoutes.FIELD_UPDATE, body, cancellationToken);
        return ToolResults.Ok(saved, $"Registration field {fieldId} updated ({string.Join(", ", patch.Select(p => p.Key))}).");
    });

    [McpServerTool(Name = "field_delete", Title = "Delete registration field", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description("DESTRUCTIVE: deletes a registration field of a campaign. Cannot be undone: confirm with the user first.")]
    public Task<CallToolResult> FieldDelete(
        [Description("Field id (from campaign_get → campaignFields).")] long fieldId,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(fieldId, nameof(fieldId));
        var result = await Api.DeleteAsync(ApiRoutes.Format(ApiRoutes.FIELD_DELETE, fieldId), cancellationToken);
        return ToolResults.Ok(result, $"Registration field {fieldId} deleted.");
    });
}
