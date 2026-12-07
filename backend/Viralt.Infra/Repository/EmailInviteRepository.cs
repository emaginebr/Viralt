using Microsoft.EntityFrameworkCore;
using Viralt.Domain.Models;
using Viralt.DTO.Campaign;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Infra.Repository;

public class EmailInviteRepository : IEmailInviteRepository<EmailInvite>
{
    private readonly ViraltContext _context;

    public EmailInviteRepository(ViraltContext context)
    {
        _context = context;
    }

    public bool ExistsByCampaignAndEmail(long campaignId, string email)
    {
        return _context.EmailInvites.Any(x => x.CampaignId == campaignId && x.Email == email);
    }

    public IEnumerable<EmailInvite> ListByClient(long clientId)
    {
        return _context.EmailInvites
            .Where(x => x.ClientId == clientId)
            .OrderByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.InviteId)
            .ToList();
    }

    public int CountByClient(long clientId)
    {
        return _context.EmailInvites.Count(x => x.ClientId == clientId);
    }

    public long? InsertAndCredit(EmailInvite invite, int pointsToAdd)
    {
        var client = _context.Clients.Find(invite.ClientId)
            ?? throw new KeyNotFoundException($"Client {invite.ClientId} not found.");

        var completion = new ClientEntry
        {
            ClientId = invite.ClientId,
            EntryId = invite.EntryId,
            Status = ClientEntryStatus.APPROVED,
            CompletedAt = invite.CreatedAt,
            EntriesEarned = pointsToAdd,
            Verified = false
        };

        client.TotalEntries += pointsToAdd;
        _context.EmailInvites.Add(invite);
        _context.ClientEntries.Add(completion);
        try
        {
            _context.SaveChanges();
        }
        catch (DbUpdateException)
        {
            // Unique (campaign_id, email): invited meanwhile by someone else. Nothing was persisted;
            // leave the context as it was before this call.
            _context.Entry(invite).State = EntityState.Detached;
            _context.Entry(completion).State = EntityState.Detached;
            client.TotalEntries -= pointsToAdd;
            _context.Entry(client).State = EntityState.Unchanged;
            return null;
        }
        return completion.ClientEntryId;
    }

    public void RemoveAndDebit(EmailInvite invite, long clientEntryId, int pointsToSubtract)
    {
        var client = _context.Clients.Find(invite.ClientId)
            ?? throw new KeyNotFoundException($"Client {invite.ClientId} not found.");
        var completion = _context.ClientEntries.Find(clientEntryId);
        var stored = _context.EmailInvites.Find(invite.InviteId);

        client.TotalEntries -= pointsToSubtract;
        if (completion != null)
            _context.ClientEntries.Remove(completion);
        if (stored != null)
            _context.EmailInvites.Remove(stored);
        _context.SaveChanges();
    }

    public void MarkRegistered(long campaignId, string email, long registeredClientId)
    {
        var invite = _context.EmailInvites.FirstOrDefault(x => x.CampaignId == campaignId && x.Email == email);
        if (invite == null || invite.RegisteredClientId.HasValue)
            return;
        invite.RegisteredClientId = registeredClientId;
        _context.SaveChanges();
    }
}
