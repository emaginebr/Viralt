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
