using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.DTO.Billing;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

/// <inheritdoc cref="IPlanLimitService"/>
public class PlanLimitService : IPlanLimitService
{
    public const string MSG_CAMPAIGNS = "Seu plano permite {0} campanha(s). Faça upgrade para criar mais.";
    public const string MSG_BRANDS = "Seu plano permite {0} marca(s). Faça upgrade para criar mais.";
    public const string MSG_TEAM = "O plano Gratuito não inclui time. Faça upgrade para convidar pessoas e trabalhar em equipe.";
    public const string MSG_TEAM_OWNER = "O plano do dono deste time não inclui time. Peça ao dono para fazer upgrade.";
    public const string MSG_MCP = "O MCP está disponível nos planos Business e Enterprise.";
    public const string MSG_SOCIAL = "No plano Gratuito, use apenas 'Visitar perfil' no Instagram e os métodos de visitar link. Faça upgrade para usar seguir, curtir, comentar, marcar amigos, compartilhar e publicar.";

    private readonly IPlanService _planService;
    private readonly ICampaignRepository<Campaign> _campaignRepository;
    private readonly IBrandRepository<Brand> _brandRepository;
    private readonly ITeamMemberRepository<TeamMember> _teamMemberRepository;

    public PlanLimitService(
        IPlanService planService,
        ICampaignRepository<Campaign> campaignRepository,
        IBrandRepository<Brand> brandRepository,
        ITeamMemberRepository<TeamMember> teamMemberRepository)
    {
        _planService = planService;
        _campaignRepository = campaignRepository;
        _brandRepository = brandRepository;
        _teamMemberRepository = teamMemberRepository;
    }

    public void EnsureCanCreateCampaign(long ownerId)
    {
        var plan = _planService.GetEffectivePlan(ownerId);
        if (plan.MaxCampaigns is not int max)
            return;
        var current = _campaignRepository.CountByUser(ownerId);
        if (current >= max)
            throw new PlanLimitException(string.Format(MSG_CAMPAIGNS, max), PlanLimitKinds.CAMPAIGNS, current, max,
                RequiredPlan(p => p.MaxCampaigns is null || p.MaxCampaigns > current));
    }

    public void EnsureCanCreateBrand(long ownerId)
    {
        var plan = _planService.GetEffectivePlan(ownerId);
        if (plan.MaxBrands is not int max)
            return;
        var current = _brandRepository.CountByUser(ownerId);
        if (current >= max)
            throw new PlanLimitException(string.Format(MSG_BRANDS, max), PlanLimitKinds.BRANDS, current, max,
                RequiredPlan(p => p.MaxBrands is null || p.MaxBrands > current));
    }

    public void EnsureTeamAllowed(long ownerId)
    {
        if (IsTeamAllowed(ownerId))
            return;
        throw TeamException(forMember: false);
    }

    public void EnsureCanJoinTeam(long ownerId)
    {
        if (IsTeamAllowed(ownerId))
            return;
        throw TeamException(forMember: true);
    }

    public void EnsureMcpAllowed(long userId)
    {
        if (_planService.GetEffectivePlan(userId).Mcp)
            return;
        throw McpException();
    }

    public void EnsureEntryTypeAllowed(long ownerId, int entryType)
    {
        if (!PlanCatalog.RequiresPaidPlan(entryType))
            return;
        if (PlanCatalog.AllowsEntryType(_planService.GetEffectivePlan(ownerId), entryType))
            return;
        throw new PlanLimitException(MSG_SOCIAL, PlanLimitKinds.SOCIAL, null, null, RequiredPlan(p => p.AllSocialActions));
    }

    public bool IsTeamAllowed(long ownerId) => _planService.GetEffectivePlan(ownerId).Team;

    public async Task<bool> IsMcpAllowedAsync(long userId) => (await _planService.GetEffectivePlanAsync(userId)).Mcp;

    public bool HasViraltBadge(long ownerId) => _planService.GetEffectivePlan(ownerId).ViraltBadge;

    public int? MaxBrands(long ownerId) => _planService.GetEffectivePlan(ownerId).MaxBrands;

    public PlanUsageInfo GetUsage(long ownerId) => new()
    {
        Campaigns = _campaignRepository.CountByUser(ownerId),
        Brands = _brandRepository.CountByUser(ownerId),
        Members = _teamMemberRepository.CountByOwner(ownerId)
    };

    /// <summary>403 <c>PLAN_LIMIT_REACHED</c> (<c>limit: team</c>); the member joining sees a message about the owner's plan.</summary>
    public static PlanLimitException TeamException(bool forMember) =>
        new(forMember ? MSG_TEAM_OWNER : MSG_TEAM, PlanLimitKinds.TEAM, null, 0, RequiredPlan(p => p.Team));

    /// <summary>403 <c>PLAN_LIMIT_REACHED</c> (<c>limit: mcp</c>), also used by the personal access token handler.</summary>
    public static PlanLimitException McpException() =>
        new(MSG_MCP, PlanLimitKinds.MCP, null, null, RequiredPlan(p => p.Mcp));

    private static string RequiredPlan(Func<PlanDefinition, bool> predicate) =>
        PlanCatalog.Cheapest(p => p.IsPaid && predicate(p))?.Key ?? PlanCatalog.ENTERPRISE;
}
