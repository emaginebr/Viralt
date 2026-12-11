using System.Security.Claims;
using GreenDonut;
using HotChocolate;
using HotChocolate.Resolvers;
using HotChocolate.Types;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.DTO.Access;
using Viralt.Infra.Context;

namespace Viralt.GraphQL.Types;

/// <summary>
/// <c>Campaign.owner</c>, <c>Campaign.access</c> and <c>Campaign.createdByUserId</c> (feature 016,
/// research R9). The Campaign type is shared by the Admin and Public queries, so the three fields are
/// null unless the session user reads the campaign (owner or member of the owner's team): an anonymous
/// visitor or another organizer never sees who owns or created a campaign.
/// </summary>
[ExtendObjectType(typeof(Campaign))]
public class CampaignAccessExtension
{
    [GraphQLName("owner")]
    public async Task<OwnerInfo?> GetOwnerAsync([Parent] Campaign campaign, IResolverContext context,
        CampaignAccessDataLoader loader, CancellationToken cancellationToken)
        => (await LoadAsync(campaign, context, loader, cancellationToken))?.Owner;

    [GraphQLName("access")]
    public async Task<AccessInfo?> GetAccessAsync([Parent] Campaign campaign, IResolverContext context,
        CampaignAccessDataLoader loader, CancellationToken cancellationToken)
        => (await LoadAsync(campaign, context, loader, cancellationToken))?.Access;

    [GraphQLName("createdByUserId")]
    public async Task<long?> GetCreatedByUserIdAsync([Parent] Campaign campaign, IResolverContext context,
        CampaignAccessDataLoader loader, CancellationToken cancellationToken)
        => (await LoadAsync(campaign, context, loader, cancellationToken))?.CreatedByUserId;

    private static async Task<CampaignAccessRow?> LoadAsync(Campaign campaign, IResolverContext context,
        CampaignAccessDataLoader loader, CancellationToken cancellationToken)
    {
        var userId = SessionUserId(context);
        if (userId is not long id || campaign.CampaignId <= 0)
            return null;
        return await loader.LoadAsync(new CampaignAccessKey(campaign.CampaignId, id), cancellationToken);
    }

    /// <summary>User of the session (<c>sub</c>); null for anonymous requests (public queries).</summary>
    private static long? SessionUserId(IResolverContext context)
    {
        var principal = context.GetGlobalStateOrDefault<ClaimsPrincipal>(nameof(ClaimsPrincipal));
        var value = principal?.FindFirst("sub")?.Value ?? principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return long.TryParse(value, out var userId) && userId > 0 ? userId : null;
    }
}

/// <summary>Campaign × session user.</summary>
public readonly record struct CampaignAccessKey(long CampaignId, long UserId);

/// <summary>Access data of a campaign for one user (absent when the user cannot read it).</summary>
public class CampaignAccessRow
{
    public OwnerInfo Owner { get; init; } = null!;
    public AccessInfo Access { get; init; } = null!;
    public long? CreatedByUserId { get; init; }
}

/// <summary>
/// Owner, role and creator of campaigns, one batch per request (feature 016). Uses its own scope (and
/// its own <see cref="IAccessService"/>): the resolvers of a request may run in parallel. The role is
/// computed once per brand of a team (permissions are per brand), never per campaign.
/// </summary>
public class CampaignAccessDataLoader : BatchDataLoader<CampaignAccessKey, CampaignAccessRow>
{
    private readonly IServiceScopeFactory _scopeFactory;

    public CampaignAccessDataLoader(IServiceScopeFactory scopeFactory, IBatchScheduler batchScheduler, DataLoaderOptions options)
        : base(batchScheduler, options)
    {
        _scopeFactory = scopeFactory;
    }

    protected override async Task<IReadOnlyDictionary<CampaignAccessKey, CampaignAccessRow>> LoadBatchAsync(
        IReadOnlyList<CampaignAccessKey> keys, CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ViraltContext>();
        var access = scope.ServiceProvider.GetRequiredService<IAccessService>();

        var ids = keys.Select(k => k.CampaignId).Distinct().ToList();
        var campaigns = await context.Campaigns
            .AsNoTracking()
            .Where(c => ids.Contains(c.CampaignId))
            .Select(c => new Campaign { CampaignId = c.CampaignId, UserId = c.UserId, BrandId = c.BrandId, CreatedByUserId = c.CreatedByUserId })
            .ToDictionaryAsync(c => c.CampaignId, cancellationToken);

        var result = new Dictionary<CampaignAccessKey, CampaignAccessRow>();
        foreach (var byUser in keys.GroupBy(k => k.UserId))
        {
            var userId = byUser.Key;
            HashSet<long> readable;
            try
            {
                readable = access.ReadableOwnerIds(userId).ToHashSet();
            }
            catch (ForbiddenException)
            {
                // Unconfirmed account: only its own campaigns (public queries stay usable).
                readable = new HashSet<long> { userId };
            }

            var roles = new Dictionary<(long Owner, long? Brand), BrandRole>();
            foreach (var key in byUser.Distinct())
            {
                if (!campaigns.TryGetValue(key.CampaignId, out var campaign))
                    continue;

                BrandRole role;
                if (campaign.UserId == userId)
                    role = BrandRole.Owner;
                else if (!readable.Contains(campaign.UserId))
                    role = BrandRole.None;
                else if (!roles.TryGetValue((campaign.UserId, campaign.BrandId), out role))
                    roles[(campaign.UserId, campaign.BrandId)] = role = access.GetCampaignRole(campaign, userId);

                if (role == BrandRole.None)
                    continue;

                result[key] = new CampaignAccessRow
                {
                    Owner = access.ToOwnerInfo(campaign.UserId),
                    Access = access.ToAccessInfo(role),
                    CreatedByUserId = campaign.CreatedByUserId
                };
            }
        }
        return result;
    }
}
