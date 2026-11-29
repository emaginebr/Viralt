using System.Security.Claims;
using HotChocolate;
using HotChocolate.Authorization;
using HotChocolate.Data;
using HotChocolate.Types;
using Viralt.Domain.Models;
using Viralt.GraphQL.Admin.Types;
using Viralt.Infra.Context;

namespace Viralt.GraphQL.Admin;

/// <summary>
/// Organizer queries. Every resolver is filtered by <c>Campaign.UserId == claim sub</c> (research
/// R4): a campaign of another organizer behaves exactly like a missing one (empty result).
/// </summary>
[ExtendObjectType("Query")]
public class AdminQuery
{
    [Authorize]
    [UseOffsetPaging]
    [UseProjection]
    [UseFiltering]
    [UseSorting]
    public IQueryable<Campaign> GetCampaigns(ViraltContext context, ClaimsPrincipal claimsPrincipal)
    {
        var userId = claimsPrincipal.GetUserId();
        return context.Campaigns
            .Where(c => c.UserId == userId)
            .OrderByDescending(c => c.CampaignId);
    }

    [Authorize]
    [UseProjection]
    public IQueryable<Campaign> GetCampaignById(ViraltContext context, ClaimsPrincipal claimsPrincipal, long id)
    {
        var userId = claimsPrincipal.GetUserId();
        return context.Campaigns.Where(c => c.CampaignId == id && c.UserId == userId);
    }

    [Authorize]
    [UseProjection]
    public IQueryable<Campaign> GetCampaignBySlug(ViraltContext context, ClaimsPrincipal claimsPrincipal, string slug)
    {
        var userId = claimsPrincipal.GetUserId();
        return context.Campaigns.Where(c => c.Slug == slug && c.UserId == userId);
    }

    [Authorize]
    [UseProjection]
    public IQueryable<Prize> GetPrizesByCampaign(ViraltContext context, ClaimsPrincipal claimsPrincipal, long campaignId)
    {
        var userId = claimsPrincipal.GetUserId();
        return context.Prizes
            .Where(p => p.CampaignId == campaignId && p.Campaign.UserId == userId)
            .OrderBy(p => p.SortOrder);
    }

    [Authorize]
    [UseProjection]
    public IQueryable<Winner> GetWinnersByCampaign(ViraltContext context, ClaimsPrincipal claimsPrincipal, long campaignId)
    {
        var userId = claimsPrincipal.GetUserId();
        return context.Winners
            .Where(w => w.CampaignId == campaignId && w.Campaign.UserId == userId)
            .OrderByDescending(w => w.SelectedAt);
    }

    [Authorize]
    [UseOffsetPaging]
    [UseProjection]
    [UseFiltering]
    [UseSorting]
    public IQueryable<Client> GetClientsByCampaign(ViraltContext context, ClaimsPrincipal claimsPrincipal, long campaignId)
    {
        var userId = claimsPrincipal.GetUserId();
        return context.Clients
            .Where(c => c.CampaignId == campaignId && c.Campaign.UserId == userId)
            .OrderByDescending(c => c.CreatedAt);
    }

    [Authorize]
    [UseProjection]
    public IQueryable<Client> GetClientById(ViraltContext context, ClaimsPrincipal claimsPrincipal, long id)
    {
        var userId = claimsPrincipal.GetUserId();
        return context.Clients.Where(c => c.ClientId == id && c.Campaign.UserId == userId);
    }

    [Authorize]
    public CampaignAnalytics GetCampaignAnalytics(ViraltContext context, ClaimsPrincipal claimsPrincipal, long campaignId)
    {
        var userId = claimsPrincipal.GetUserId();
        var campaign = context.Campaigns.FirstOrDefault(c => c.CampaignId == campaignId && c.UserId == userId);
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
    public DashboardAnalytics GetDashboardAnalytics(ViraltContext context, ClaimsPrincipal claimsPrincipal)
    {
        var userId = claimsPrincipal.GetUserId();
        return new DashboardAnalytics
        {
            ActiveCampaigns = context.Campaigns.Count(c => c.UserId == userId && c.Status == 2),
            TotalParticipantsAll = (int)context.Clients.LongCount(c => c.Campaign.UserId == userId),
            // Sum of entries (each action is worth CampaignEntry.Entries, plus referral bonuses), not
            // the number of client_entries rows.
            TotalEntriesAll = (int)context.Clients
                .Where(c => c.Campaign.UserId == userId)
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
}
