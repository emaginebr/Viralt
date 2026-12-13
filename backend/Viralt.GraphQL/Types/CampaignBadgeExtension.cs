using GreenDonut;
using HotChocolate;
using HotChocolate.Types;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Infra.Context;

namespace Viralt.GraphQL.Types;

/// <summary>
/// <c>Campaign.showViraltBadge</c> (feature 017, research R7): true when the effective plan of the campaign
/// owner (<c>campaigns.user_id</c>) shows "Feito com Viralt" on the public page and the widget (free plan).
/// Shared by the Admin and Public queries. Keyed by <c>campaignId</c> (always projected; the public type
/// hides <c>userId</c>) and batched by <see cref="ViraltBadgeByCampaignDataLoader"/>.
/// </summary>
[ExtendObjectType(typeof(Campaign))]
public class CampaignBadgeExtension
{
    [GraphQLName("showViraltBadge")]
    public async Task<bool> GetShowViraltBadgeAsync(
        [Parent] Campaign campaign,
        ViraltBadgeByCampaignDataLoader badges,
        CancellationToken cancellationToken)
    {
        if (campaign.CampaignId <= 0)
            return true;
        return await badges.LoadAsync(campaign.CampaignId, cancellationToken);
    }
}

/// <summary>
/// Reads the owners of the campaigns of a request in one query and their effective plans (one query for
/// the ones not cached). Uses its own scope: the resolvers of a request may run in parallel and a
/// DbContext is not thread-safe. Unknown campaign or owner → free plan → badge.
/// </summary>
public class ViraltBadgeByCampaignDataLoader : BatchDataLoader<long, bool>
{
    private readonly IServiceScopeFactory _scopeFactory;

    public ViraltBadgeByCampaignDataLoader(IServiceScopeFactory scopeFactory, IBatchScheduler batchScheduler, DataLoaderOptions options)
        : base(batchScheduler, options)
    {
        _scopeFactory = scopeFactory;
    }

    protected override async Task<IReadOnlyDictionary<long, bool>> LoadBatchAsync(
        IReadOnlyList<long> keys, CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ViraltContext>();
        var plans = scope.ServiceProvider.GetRequiredService<IPlanService>();

        var ids = keys.Distinct().ToList();
        var owners = await context.Campaigns
            .AsNoTracking()
            .Where(c => ids.Contains(c.CampaignId))
            .Select(c => new { c.CampaignId, c.UserId })
            .ToDictionaryAsync(c => c.CampaignId, c => c.UserId, cancellationToken);
        var effective = await plans.GetEffectivePlansAsync(owners.Values.Distinct().ToList());

        return ids.ToDictionary(
            id => id,
            id => !owners.TryGetValue(id, out var ownerId)
                  || !effective.TryGetValue(ownerId, out var plan)
                  || plan.ViraltBadge);
    }
}
