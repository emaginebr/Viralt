using Microsoft.EntityFrameworkCore;
using Viralt.Domain.Models;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Infra.Repository;

public class ClientRepository : IClientRepository<Client>
{
    private readonly ViraltContext _context;

    public ClientRepository(ViraltContext context)
    {
        _context = context;
    }

    public Client GetById(long clientId)
    {
        return _context.Clients.Find(clientId);
    }

    public Client GetByToken(string token)
    {
        return _context.Clients.FirstOrDefault(x => x.Token == token);
    }

    public Client GetByEmail(long campaignId, string email)
    {
        // Case-insensitive (lower() in SQL), so rows stored before the normalization also match.
        var normalized = Client.NormalizeEmail(email);
        return _context.Clients.FirstOrDefault(x => x.CampaignId == campaignId && x.Email.ToLower() == normalized);
    }

    public Client GetByReferralToken(long campaignId, string referralToken)
    {
        if (string.IsNullOrWhiteSpace(referralToken))
            return null;
        return _context.Clients.FirstOrDefault(x => x.CampaignId == campaignId && x.ReferralToken == referralToken);
    }

    public bool ExistsReferralToken(long campaignId, string referralToken)
    {
        return _context.Clients.Any(x => x.CampaignId == campaignId && x.ReferralToken == referralToken);
    }

    public IEnumerable<Client> ListClients(long campaignId)
    {
        return _context.Clients.Where(x => x.CampaignId == campaignId).ToList();
    }

    public int CountOtherCampaignsByEmail(long ownerUserId, string email, long excludeCampaignId)
    {
        var normalized = Client.NormalizeEmail(email);
        if (string.IsNullOrEmpty(normalized))
            return 0;

        return (from client in _context.Clients
                join campaign in _context.Campaigns on client.CampaignId equals campaign.CampaignId
                where campaign.UserId == ownerUserId
                      && client.CampaignId != excludeCampaignId
                      && client.Email != null
                      && client.Email.Trim().ToLower() == normalized
                select client.CampaignId)
            .Distinct()
            .Count();
    }

    public IList<DateTime> ListCreatedAtByCampaign(long campaignId)
    {
        return _context.Clients
            .AsNoTracking()
            .Where(x => x.CampaignId == campaignId && !x.IsDisqualified)
            .Select(x => x.CreatedAt)
            .ToList();
    }

    public IList<(long CampaignId, int Participants, long Points)> SummarizeByCampaigns(IReadOnlyCollection<long> campaignIds)
    {
        var ids = campaignIds.ToList();
        return _context.Clients
            .AsNoTracking()
            .Where(x => ids.Contains(x.CampaignId) && !x.IsDisqualified)
            .GroupBy(x => x.CampaignId)
            .Select(g => new { CampaignId = g.Key, Participants = g.Count(), Points = g.Sum(x => (long)x.TotalEntries) })
            .AsEnumerable()
            .Select(g => (g.CampaignId, g.Participants, g.Points))
            .ToList();
    }

    public IList<(long CampaignId, DateTime CreatedAt)> ListCreatedAtByCampaigns(IReadOnlyCollection<long> campaignIds, DateTime sinceUtc)
    {
        var ids = campaignIds.ToList();
        return _context.Clients
            .AsNoTracking()
            .Where(x => ids.Contains(x.CampaignId) && !x.IsDisqualified && x.CreatedAt >= sinceUtc)
            .Select(x => new { x.CampaignId, x.CreatedAt })
            .AsEnumerable()
            .Select(x => (x.CampaignId, x.CreatedAt))
            .ToList();
    }

    public Client Insert(Client model)
    {
        _context.Clients.Add(model);
        _context.SaveChanges();
        return model;
    }

    public Client Update(Client model)
    {
        var existing = _context.Clients.Find(model.ClientId)
            ?? throw new KeyNotFoundException($"Client {model.ClientId} not found.");

        _context.Entry(existing).CurrentValues.SetValues(model);
        _context.SaveChanges();
        return existing;
    }

    public void Delete(long clientId)
    {
        var entity = _context.Clients.Find(clientId)
            ?? throw new KeyNotFoundException($"Client {clientId} not found.");
        _context.Clients.Remove(entity);
        _context.SaveChanges();
    }
}
