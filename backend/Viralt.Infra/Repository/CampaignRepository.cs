using Microsoft.EntityFrameworkCore;
using Viralt.Domain.Models;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Infra.Repository;

public class CampaignRepository : ICampaignRepository<Campaign>
{
    private readonly ViraltContext _context;

    public CampaignRepository(ViraltContext context)
    {
        _context = context;
    }

    public Campaign GetById(long campaignId)
    {
        return _context.Campaigns.Find(campaignId);
    }

    public Campaign GetBySlug(string slug)
    {
        return _context.Campaigns.FirstOrDefault(x => x.Slug == slug);
    }

    public IEnumerable<Campaign> ListCampaigns(int take)
    {
        return _context.Campaigns.OrderBy(x => x.Title).Take(take).ToList();
    }

    public IEnumerable<Campaign> ListByUser(long userId)
    {
        return _context.Campaigns.Where(x => x.UserId == userId).ToList();
    }

    public Campaign Insert(Campaign model)
    {
        _context.Campaigns.Add(model);
        _context.SaveChanges();
        return model;
    }

    public Campaign Update(Campaign model)
    {
        var existing = _context.Campaigns.Find(model.CampaignId);
        if (existing == null)
            throw new KeyNotFoundException($"Campaign {model.CampaignId} not found.");

        _context.Entry(existing).CurrentValues.SetValues(model);
        _context.SaveChanges();
        return existing;
    }

    public bool IsImageReferenced(string imageKey)
    {
        if (string.IsNullOrEmpty(imageKey))
            return false;

        return _context.Campaigns.Any(c => c.LogoImage == imageKey || c.TopImage == imageKey || c.BgImage == imageKey)
            || _context.Prizes.Any(p => p.Image == imageKey)
            // Feature 014 (research R5): brand logos share the campaigns/{userId}/ keys.
            || _context.Brands.Any(b => b.LogoImage == imageKey);
    }

    public IList<(long CampaignId, string Title, string Slug, int Status, long ViewCount)> ListSummariesByOwners(IReadOnlyCollection<long> ownerIds)
    {
        var owners = ownerIds.ToList();
        return _context.Campaigns
            .AsNoTracking()
            .Where(c => owners.Contains(c.UserId))
            .Select(c => new { c.CampaignId, c.Title, c.Slug, c.Status, c.ViewCount })
            .AsEnumerable()
            .Select(c => (c.CampaignId, c.Title, c.Slug, c.Status, c.ViewCount))
            .ToList();
    }

    public int CountByUser(long userId)
    {
        return _context.Campaigns.Count(c => c.UserId == userId);
    }

    public bool HasParticipants(long campaignId)
    {
        return _context.Clients.Any(c => c.CampaignId == campaignId);
    }

    public IReadOnlySet<long> ListIdsWithParticipants(long userId)
    {
        return _context.Clients
            .Where(c => c.Campaign.UserId == userId)
            .Select(c => c.CampaignId)
            .Distinct()
            .ToHashSet();
    }

    public void Delete(long campaignId)
    {
        var entity = _context.Campaigns.Find(campaignId)
            ?? throw new KeyNotFoundException($"Campaign {campaignId} not found.");
        _context.Campaigns.Remove(entity);
        _context.SaveChanges();
    }
}
