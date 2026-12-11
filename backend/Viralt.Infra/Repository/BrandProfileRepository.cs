using Viralt.Domain.Models;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Infra.Repository;

public class BrandProfileRepository : IBrandProfileRepository<BrandProfile>
{
    /// <summary><c>BrandNetwork.Link</c>: extra links may repeat (no unique index).</summary>
    private const int LINK_NETWORK = 99;

    private readonly ViraltContext _context;

    public BrandProfileRepository(ViraltContext context)
    {
        _context = context;
    }

    public IList<BrandProfile> ListByBrand(long brandId)
    {
        return _context.BrandProfiles
            .Where(p => p.BrandId == brandId)
            .OrderBy(p => p.Network)
            .ThenBy(p => p.BrandProfileId)
            .ToList();
    }

    public IList<BrandProfile> ReplaceForBrand(long brandId, IEnumerable<BrandProfile> profiles)
    {
        var incoming = (profiles ?? Enumerable.Empty<BrandProfile>()).ToList();
        var current = _context.BrandProfiles.Where(p => p.BrandId == brandId).ToList();
        var kept = new HashSet<BrandProfile>();

        foreach (var profile in incoming)
        {
            // Same network (unique index) or same extra link: updated in place, so the partial
            // unique index (brand_id, network) never sees a delete + insert of the same network.
            var match = current.FirstOrDefault(c => !kept.Contains(c) && c.Network == profile.Network
                && (profile.Network != LINK_NETWORK || string.Equals(c.Url, profile.Url, StringComparison.Ordinal)));
            if (match != null)
            {
                match.Url = profile.Url;
                match.Label = profile.Label;
                kept.Add(match);
                continue;
            }

            profile.BrandProfileId = 0;
            profile.BrandId = brandId;
            _context.BrandProfiles.Add(profile);
        }

        _context.BrandProfiles.RemoveRange(current.Where(c => !kept.Contains(c)));
        _context.SaveChanges();
        return ListByBrand(brandId);
    }
}
