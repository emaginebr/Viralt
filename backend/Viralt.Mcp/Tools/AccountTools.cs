using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Viralt.Mcp.Api;

namespace Viralt.Mcp.Tools;

/// <summary>Account of the token owner (read only: profile, password and tokens are managed in the panel).</summary>
[McpServerToolType]
public sealed class AccountTools : ToolBase
{
    public AccountTools(ViraltApiClient api, ILogger<AccountTools> logger) : base(api, logger)
    {
    }

    [McpServerTool(Name = "account_get_profile", Title = "Get my profile", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Profile of the account that owns the access token: userId, name, email, emailConfirmed, createdAt. " +
                 "Changing profile, password or access tokens is only possible in the Viralt panel.")]
    public Task<CallToolResult> AccountGetProfile(CancellationToken cancellationToken = default) => Run(async () =>
    {
        var profile = await Api.GetJsonAsync(ApiRoutes.AUTH_ME, cancellationToken);
        return ToolResults.Ok(profile, $"Signed in as {profile?["name"]} <{profile?["email"]}>.");
    });
}
