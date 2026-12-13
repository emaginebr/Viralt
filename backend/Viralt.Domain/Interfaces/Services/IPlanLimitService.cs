using Viralt.DTO.Billing;

namespace Viralt.Domain.Interfaces.Services;

/// <summary>
/// Limits of the plan of the <b>owner</b> of the account (feature 017, research R4). Every refusal is
/// a <c>PlanLimitException</c>: 403 <c>PLAN_LIMIT_REACHED</c> with <c>limit</c>, <c>current</c>,
/// <c>max</c> and the cheapest <c>requiredPlan</c>. Nothing is ever deleted above a limit: only new
/// creations are refused.
/// </summary>
public interface IPlanLimitService
{
    /// <summary>One more campaign for <paramref name="ownerId"/> (campaigns are counted by owner, any status).</summary>
    void EnsureCanCreateCampaign(long ownerId);

    /// <summary>One more brand for <paramref name="ownerId"/>.</summary>
    void EnsureCanCreateBrand(long ownerId);

    /// <summary>The plan of <paramref name="ownerId"/> includes a team (invites and joins).</summary>
    void EnsureTeamAllowed(long ownerId);

    /// <summary>Same rule as <see cref="EnsureTeamAllowed"/> for someone joining the team of <paramref name="ownerId"/>.</summary>
    void EnsureCanJoinTeam(long ownerId);

    /// <summary>The plan of <paramref name="userId"/> includes the MCP (personal access tokens).</summary>
    void EnsureMcpAllowed(long userId);

    /// <summary>The plan of <paramref name="ownerId"/> accepts tasks of <paramref name="entryType"/>.</summary>
    void EnsureEntryTypeAllowed(long ownerId, int entryType);

    /// <summary>True when the plan of <paramref name="ownerId"/> includes a team (no exception).</summary>
    bool IsTeamAllowed(long ownerId);

    /// <summary>True when the plan of <paramref name="userId"/> includes the MCP (no exception).</summary>
    Task<bool> IsMcpAllowedAsync(long userId);

    /// <summary>True when the pages and e-mails of <paramref name="ownerId"/> show "Feito com Viralt".</summary>
    bool HasViraltBadge(long ownerId);

    /// <summary>Brand limit of the plan of <paramref name="ownerId"/> (<c>null</c> = unlimited).</summary>
    int? MaxBrands(long ownerId);

    /// <summary>Campaigns, brands and team members of <paramref name="ownerId"/>.</summary>
    PlanUsageInfo GetUsage(long ownerId);
}
