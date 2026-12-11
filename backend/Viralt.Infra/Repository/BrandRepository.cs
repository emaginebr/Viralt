using Microsoft.EntityFrameworkCore;
using Viralt.Domain.Models;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Infra.Repository;

public class BrandRepository : IBrandRepository<Brand>
{
    private readonly ViraltContext _context;

    public BrandRepository(ViraltContext context)
    {
        _context = context;
    }

    public Brand GetById(long brandId)
    {
        return _context.Brands
            .Include(x => x.Profiles)
            .FirstOrDefault(x => x.BrandId == brandId);
    }

    public Brand GetByIdAndUser(long brandId, long userId)
    {
        return _context.Brands
            .Include(x => x.Profiles)
            .FirstOrDefault(x => x.BrandId == brandId && x.UserId == userId);
    }

    public IEnumerable<Brand> ListByUser(long userId)
    {
        return _context.Brands
            .Include(x => x.Profiles)
            .Where(x => x.UserId == userId)
            .OrderBy(x => x.Name)
            .ThenBy(x => x.BrandId)
            .ToList();
    }

    public int CountByUser(long userId)
    {
        return _context.Brands.Count(x => x.UserId == userId);
    }

    public int CountCampaigns(long brandId)
    {
        return _context.Campaigns.Count(x => x.BrandId == brandId);
    }

    public IReadOnlyDictionary<long, int> CountCampaignsByUser(long userId)
    {
        return _context.Campaigns
            .Where(c => c.BrandId != null && c.Brand.UserId == userId)
            .GroupBy(c => c.BrandId.Value)
            .Select(g => new { BrandId = g.Key, Count = g.Count() })
            .ToDictionary(x => x.BrandId, x => x.Count);
    }

    public bool SlugExists(long userId, string slug, long? exceptBrandId = null)
    {
        return _context.Brands.Any(x => x.UserId == userId && x.Slug == slug
                                        && (!exceptBrandId.HasValue || x.BrandId != exceptBrandId.Value));
    }

    public IReadOnlyList<(long CampaignId, string CampaignTitle, int EntryType, bool UseBrandProfile, string TargetUrl)> ListEntryTargets(long brandId)
    {
        return _context.CampaignEntries
            .Where(e => e.Campaign.BrandId == brandId && (e.UseBrandProfile || e.TargetUrl != null))
            .Select(e => new { e.CampaignId, e.Campaign.Title, e.EntryType, e.UseBrandProfile, e.TargetUrl })
            .AsNoTracking()
            .ToList()
            .Select(x => (x.CampaignId, x.Title, x.EntryType, x.UseBrandProfile, x.TargetUrl))
            .ToList();
    }

    public Brand Insert(Brand model)
    {
        _context.Brands.Add(model);
        _context.SaveChanges();
        return model;
    }

    public Brand Update(Brand model)
    {
        var existing = _context.Brands.Find(model.BrandId);
        if (existing == null)
            throw new KeyNotFoundException($"Brand {model.BrandId} not found.");

        // Scalar columns only: the profile collection is replaced by BrandProfileRepository.
        _context.Entry(existing).CurrentValues.SetValues(model);
        _context.SaveChanges();
        return existing;
    }

    public void Delete(long brandId)
    {
        var entity = _context.Brands.Find(brandId)
            ?? throw new KeyNotFoundException($"Brand {brandId} not found.");
        // FKs are ClientSetNull (never cascade): the profiles are removed explicitly.
        _context.BrandProfiles.RemoveRange(_context.BrandProfiles.Where(p => p.BrandId == brandId));
        _context.Brands.Remove(entity);
        _context.SaveChanges();
    }
}
