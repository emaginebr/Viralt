using Microsoft.EntityFrameworkCore;
using Viralt.Domain.Models;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Infra.Repository;

public class ClientEntryRepository : IClientEntryRepository<ClientEntry>
{
    private readonly ViraltContext _context;

    public ClientEntryRepository(ViraltContext context)
    {
        _context = context;
    }

    public ClientEntry GetById(long clientEntryId)
    {
        return _context.ClientEntries.Find(clientEntryId);
    }

    public IEnumerable<ClientEntry> ListByClient(long clientId)
    {
        return _context.ClientEntries.Where(x => x.ClientId == clientId).ToList();
    }

    public IEnumerable<ClientEntry> ListByClientAndEntry(long clientId, long entryId)
    {
        return _context.ClientEntries
            .Where(x => x.ClientId == clientId && x.EntryId == entryId)
            .OrderByDescending(x => x.CompletedAt)
            .ToList();
    }

    public ClientEntry Insert(ClientEntry model)
    {
        _context.ClientEntries.Add(model);
        _context.SaveChanges();
        return model;
    }

    public ClientEntry InsertAndCredit(ClientEntry model, int pointsToAdd)
    {
        var client = _context.Clients.Find(model.ClientId)
            ?? throw new KeyNotFoundException($"Client {model.ClientId} not found.");

        client.TotalEntries += pointsToAdd;
        _context.ClientEntries.Add(model);
        _context.SaveChanges();
        return model;
    }

    public async Task<IReadOnlyList<ClientEntry>> ListAnswersByCampaignAsync(long campaignId, IReadOnlyCollection<int> entryTypes)
    {
        var types = entryTypes?.ToList() ?? new List<int>();
        return await _context.ClientEntries
            .Include(x => x.Entry)
            .Where(x => x.Entry != null
                        && x.Entry.CampaignId == campaignId
                        && types.Contains(x.Entry.EntryType)
                        && x.EntryValue != null
                        && x.EntryValue != "")
            .OrderBy(x => x.ClientId)
            .ThenBy(x => x.CompletedAt)
            .ThenBy(x => x.ClientEntryId)
            .ToListAsync();
    }

    public ClientEntry Update(ClientEntry model)
    {
        var existing = _context.ClientEntries.Find(model.ClientEntryId)
            ?? throw new KeyNotFoundException($"ClientEntry {model.ClientEntryId} not found.");

        _context.Entry(existing).CurrentValues.SetValues(model);
        _context.SaveChanges();
        return existing;
    }

    public void Delete(long clientEntryId)
    {
        var entity = _context.ClientEntries.Find(clientEntryId)
            ?? throw new KeyNotFoundException($"ClientEntry {clientEntryId} not found.");
        _context.ClientEntries.Remove(entity);
        _context.SaveChanges();
    }
}
