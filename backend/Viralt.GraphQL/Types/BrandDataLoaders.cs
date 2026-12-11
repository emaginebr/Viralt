using GreenDonut;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Viralt.Domain.Models;
using Viralt.Infra.Context;

namespace Viralt.GraphQL.Types;

/// <summary>
/// Brands (with profiles) by id, one query per request batch (feature 014). Uses its own scope and
/// <see cref="ViraltContext"/>: the resolvers of a request may run in parallel and a DbContext is not
/// thread-safe.
/// </summary>
public class BrandByIdDataLoader : BatchDataLoader<long, Brand>
{
    private readonly IServiceScopeFactory _scopeFactory;

    public BrandByIdDataLoader(IServiceScopeFactory scopeFactory, IBatchScheduler batchScheduler, DataLoaderOptions options)
        : base(batchScheduler, options)
    {
        _scopeFactory = scopeFactory;
    }

    protected override async Task<IReadOnlyDictionary<long, Brand>> LoadBatchAsync(
        IReadOnlyList<long> keys, CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ViraltContext>();
        return await context.Brands
            .AsNoTracking()
            .Include(b => b.Profiles)
            .Where(b => keys.Contains(b.BrandId))
            .ToDictionaryAsync(b => b.BrandId, cancellationToken);
    }
}

/// <summary>
/// Brand (with profiles) of each campaign id, one query per request batch (feature 014): resolves the
/// target of the entries that use the brand profile. Campaigns without brand are absent (null).
/// </summary>
public class BrandByCampaignDataLoader : BatchDataLoader<long, Brand>
{
    private readonly IServiceScopeFactory _scopeFactory;

    public BrandByCampaignDataLoader(IServiceScopeFactory scopeFactory, IBatchScheduler batchScheduler, DataLoaderOptions options)
        : base(batchScheduler, options)
    {
        _scopeFactory = scopeFactory;
    }

    protected override async Task<IReadOnlyDictionary<long, Brand>> LoadBatchAsync(
        IReadOnlyList<long> keys, CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ViraltContext>();
        var links = await context.Campaigns
            .AsNoTracking()
            .Where(c => keys.Contains(c.CampaignId) && c.BrandId != null)
            .Select(c => new { c.CampaignId, BrandId = c.BrandId!.Value })
            .ToListAsync(cancellationToken);
        if (links.Count == 0)
            return new Dictionary<long, Brand>();

        var brandIds = links.Select(l => l.BrandId).Distinct().ToList();
        var brands = await context.Brands
            .AsNoTracking()
            .Include(b => b.Profiles)
            .Where(b => brandIds.Contains(b.BrandId))
            .ToDictionaryAsync(b => b.BrandId, cancellationToken);

        return links
            .Where(l => brands.ContainsKey(l.BrandId))
            .ToDictionary(l => l.CampaignId, l => brands[l.BrandId]);
    }
}
