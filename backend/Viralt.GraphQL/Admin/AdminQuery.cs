using System.Security.Claims;
using HotChocolate;
using HotChocolate.Authorization;
using HotChocolate.Data;
using HotChocolate.Types;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.GraphQL.Admin.Types;
using Viralt.Infra.Context;

namespace Viralt.GraphQL.Admin;

/// <summary>
/// Organizer queries. Every resolver is filtered by the owners the user reads (feature 016, research
/// R2/R6: the user plus the owners of the teams it belongs to, <see cref="IAccessService.ReadableOwnerIds"/>);
/// a campaign of anyone else behaves exactly like a missing one (empty result). An account with an
/// unconfirmed e-mail gets the GraphQL error <c>EMAIL_NOT_CONFIRMED</c>. Personal data stays out of the
/// schema (<c>ClientPublicType</c>), so reading members see the same as the owner here.
/// </summary>
[ExtendObjectType("Query")]
public class AdminQuery
{
    [Authorize]
    [UseOffsetPaging]
    [UseProjection]
    [UseFiltering]
    [UseSorting]
    public IQueryable<Campaign> GetCampaigns(ViraltContext context, ClaimsPrincipal claimsPrincipal, [Service] IAccessService access)
    {
        var owners = claimsPrincipal.ReadableOwners(access);
        return context.Campaigns
            .Where(c => owners.Contains(c.UserId))
            .OrderByDescending(c => c.CampaignId);
    }

    [Authorize]
    [UseProjection]
    public IQueryable<Campaign> GetCampaignById(ViraltContext context, ClaimsPrincipal claimsPrincipal, [Service] IAccessService access, long id)
    {
        var owners = claimsPrincipal.ReadableOwners(access);
        return context.Campaigns.Where(c => c.CampaignId == id && owners.Contains(c.UserId));
    }

    [Authorize]
    [UseProjection]
    public IQueryable<Campaign> GetCampaignBySlug(ViraltContext context, ClaimsPrincipal claimsPrincipal, [Service] IAccessService access, string slug)
    {
        var owners = claimsPrincipal.ReadableOwners(access);
        return context.Campaigns.Where(c => c.Slug == slug && owners.Contains(c.UserId));
    }

    [Authorize]
    [UseProjection]
    public IQueryable<Prize> GetPrizesByCampaign(ViraltContext context, ClaimsPrincipal claimsPrincipal, [Service] IAccessService access, long campaignId)
    {
        var owners = claimsPrincipal.ReadableOwners(access);
        return context.Prizes
            .Where(p => p.CampaignId == campaignId && owners.Contains(p.Campaign.UserId))
            .OrderBy(p => p.SortOrder);
    }

    [Authorize]
    [UseProjection]
    public IQueryable<Winner> GetWinnersByCampaign(ViraltContext context, ClaimsPrincipal claimsPrincipal, [Service] IAccessService access, long campaignId)
    {
        var owners = claimsPrincipal.ReadableOwners(access);
        return context.Winners
            .Where(w => w.CampaignId == campaignId && owners.Contains(w.Campaign.UserId))
            .OrderByDescending(w => w.SelectedAt);
    }

    [Authorize]
    [UseOffsetPaging]
    [UseProjection]
    [UseFiltering]
    [UseSorting]
    public IQueryable<Client> GetClientsByCampaign(ViraltContext context, ClaimsPrincipal claimsPrincipal, [Service] IAccessService access, long campaignId)
    {
        var owners = claimsPrincipal.ReadableOwners(access);
        return context.Clients
            .Where(c => c.CampaignId == campaignId && owners.Contains(c.Campaign.UserId))
            .OrderByDescending(c => c.CreatedAt);
    }

    [Authorize]
    [UseProjection]
    public IQueryable<Client> GetClientById(ViraltContext context, ClaimsPrincipal claimsPrincipal, [Service] IAccessService access, long id)
    {
        var owners = claimsPrincipal.ReadableOwners(access);
        return context.Clients.Where(c => c.ClientId == id && owners.Contains(c.Campaign.UserId));
    }

    [Authorize]
    public CampaignAnalytics GetCampaignAnalytics(ViraltContext context, ClaimsPrincipal claimsPrincipal, [Service] IAccessService access, long campaignId)
    {
        var owners = claimsPrincipal.ReadableOwners(access);
        var campaign = context.Campaigns.FirstOrDefault(c => c.CampaignId == campaignId && owners.Contains(c.UserId));
        if (campaign == null) return new CampaignAnalytics();

        // Totals come from the participants: Client.TotalEntries is what the public flows keep up
        // to date (entry points, referral bonus, external verification). The Campaign.Total*
        // columns are not maintained by those flows.
        var clients = context.Clients.Where(c => c.CampaignId == campaignId);
        var totalParticipants = clients.LongCount();
        var totalEntries = clients.Sum(c => (long)c.TotalEntries);

        return new CampaignAnalytics
        {
            TotalParticipants = (int)totalParticipants,
            TotalEntries = (int)totalEntries,
            TotalViews = (int)campaign.ViewCount,
            ConversionRate = campaign.ViewCount > 0
                ? Math.Round((double)totalParticipants / campaign.ViewCount * 100, 2)
                : 0,
            ReferralCount = context.Referrals.Count(r => r.CampaignId == campaignId)
        };
    }

    [Authorize]
    public DashboardAnalytics GetDashboardAnalytics(ViraltContext context, ClaimsPrincipal claimsPrincipal, [Service] IAccessService access)
    {
        var owners = claimsPrincipal.ReadableOwners(access);
        return new DashboardAnalytics
        {
            ActiveCampaigns = context.Campaigns.Count(c => owners.Contains(c.UserId) && c.Status == 2),
            TotalParticipantsAll = (int)context.Clients.LongCount(c => owners.Contains(c.Campaign.UserId)),
            // Sum of entries (each action is worth CampaignEntry.Entries, plus referral bonuses), not
            // the number of client_entries rows.
            TotalEntriesAll = (int)context.Clients
                .Where(c => owners.Contains(c.Campaign.UserId))
                .Sum(c => (long)c.TotalEntries)
        };
    }
}

internal static class AdminClaimsPrincipalExtensions
{
    /// <summary>Organizer id from the <c>sub</c> claim; an invalid session is a GraphQL auth error.</summary>
    public static long GetUserId(this ClaimsPrincipal principal)
    {
        var value = principal?.FindFirst("sub")?.Value ?? principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(value) || !long.TryParse(value, out var userId) || userId <= 0)
            throw new GraphQLException(ErrorBuilder.New()
                .SetMessage("Não autorizado")
                .SetCode("AUTH_NOT_AUTHENTICATED")
                .Build());
        return userId;
    }

    /// <summary>
    /// Owners readable by the session user (<see cref="IAccessService.ReadableOwnerIds"/>, once per request);
    /// unconfirmed account → GraphQL error <c>EMAIL_NOT_CONFIRMED</c>.
    /// </summary>
    public static List<long> ReadableOwners(this ClaimsPrincipal principal, IAccessService access)
    {
        var userId = principal.GetUserId();
        try
        {
            return access.ReadableOwnerIds(userId).ToList();
        }
        catch (ForbiddenException forbidden)
        {
            throw new GraphQLException(ErrorBuilder.New()
                .SetMessage(forbidden.Message)
                .SetCode(forbidden.Code)
                .Build());
        }
    }
}
