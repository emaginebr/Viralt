using Microsoft.EntityFrameworkCore;
using Viralt.Domain.Models;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Infra.Repository;

public class CampaignEntryRepository : ICampaignEntryRepository<CampaignEntry>
{
    private readonly ViraltContext _context;

    public CampaignEntryRepository(ViraltContext context)
    {
        _context = context;
    }

    public CampaignEntry GetById(long entryId)
    {
        return _context.CampaignEntries.Find(entryId);
    }

    public IEnumerable<CampaignEntry> ListEntries(long campaignId)
    {
        return _context.CampaignEntries.Where(x => x.CampaignId == campaignId).ToList();
    }

    public IReadOnlyList<(long EntryId, int Status, int Count)> CountCompletionsByStatus(long campaignId)
    {
        return _context.ClientEntries
            .Where(x => x.EntryId != null && x.Entry.CampaignId == campaignId)
            .GroupBy(x => new { EntryId = x.EntryId.Value, x.Status })
            .Select(g => new { g.Key.EntryId, g.Key.Status, Count = g.Count() })
            .AsEnumerable()
            .Select(g => (g.EntryId, g.Status, g.Count))
            .ToList();
    }

    public IReadOnlyList<(long EntryId, int Completions, long Points, int Participants)> SummarizeApprovedCompletions(long campaignId)
    {
        return _context.ClientEntries
            .AsNoTracking()
            .Where(x => x.EntryId != null
                        && x.Status == 1
                        && x.Entry.CampaignId == campaignId
                        && !x.Client.IsDisqualified)
            .GroupBy(x => x.EntryId.Value)
            .Select(g => new
            {
                EntryId = g.Key,
                Completions = g.Count(),
                Points = g.Sum(x => (long)x.EntriesEarned),
                Participants = g.Select(x => x.ClientId).Distinct().Count()
            })
            .AsEnumerable()
            .Select(g => (g.EntryId, g.Completions, g.Points, g.Participants))
            .ToList();
    }

    public IReadOnlyList<(int EntryType, int Completions, long Points, int Participants, int Campaigns)> SummarizeApprovedCompletionsByType(
        IReadOnlyCollection<long> campaignIds, DateTime sinceUtc)
    {
        var ids = campaignIds.ToList();
        return _context.ClientEntries
            .AsNoTracking()
            .Where(x => x.EntryId != null
                        && x.Status == 1
                        && x.CompletedAt >= sinceUtc
                        && ids.Contains(x.Entry.CampaignId)
                        && !x.Client.IsDisqualified)
            .GroupBy(x => x.Entry.EntryType)
            .Select(g => new
            {
                EntryType = g.Key,
                Completions = g.Count(),
                Points = g.Sum(x => (long)x.EntriesEarned),
                Participants = g.Select(x => x.ClientId).Distinct().Count(),
                Campaigns = g.Select(x => x.Entry.CampaignId).Distinct().Count()
            })
            .AsEnumerable()
            .Select(g => (g.EntryType, g.Completions, g.Points, g.Participants, g.Campaigns))
            .ToList();
    }

    public CampaignEntry Insert(CampaignEntry model)
    {
        _context.CampaignEntries.Add(model);
        _context.SaveChanges();
        return model;
    }

    public CampaignEntry Update(CampaignEntry model)
    {
        var existing = _context.CampaignEntries.Find(model.EntryId)
            ?? throw new KeyNotFoundException($"CampaignEntry {model.EntryId} not found.");

        _context.Entry(existing).CurrentValues.SetValues(model);
        _context.SaveChanges();
        return existing;
    }

    public void Delete(long entryId)
    {
        var entity = _context.CampaignEntries.Find(entryId)
            ?? throw new KeyNotFoundException($"CampaignEntry {entryId} not found.");
        // ClientSetNull only nulls tracked dependents: load the completions so they are kept with
        // entry_id = NULL (the points already earned stay with the participants).
        _context.Entry(entity).Collection(e => e.ClientEntries).Load();
        // Same for the referrals credited by a refer-a-friend entry (referrals.entry_id = NULL).
        _context.Referrals.Where(r => r.EntryId == entryId).Load();
        _context.CampaignEntries.Remove(entity);
        _context.SaveChanges();
    }
}
