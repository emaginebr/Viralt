using Microsoft.EntityFrameworkCore;
using Viralt.Domain.Models;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Infra.Repository;

public class TeamInviteRepository : ITeamInviteRepository<TeamInvite>
{
    private readonly ViraltContext _context;

    public TeamInviteRepository(ViraltContext context)
    {
        _context = context;
    }

    public TeamInvite GetByHash(string tokenHash) =>
        _context.TeamInvites.Include(i => i.Owner).FirstOrDefault(i => i.TokenHash == tokenHash);

    public TeamInvite GetById(long inviteId) =>
        _context.TeamInvites.FirstOrDefault(i => i.TeamInviteId == inviteId);

    public IList<TeamInvite> ListPendingByOwner(long ownerUserId, DateTime since) =>
        _context.TeamInvites
            .Where(i => i.OwnerUserId == ownerUserId
                        && i.Status == (int)TeamInviteStatus.Pending
                        && (i.CreatedAt >= since || i.ExpiresAt >= since))
            .OrderByDescending(i => i.CreatedAt)
            .ThenByDescending(i => i.TeamInviteId)
            .ToList();

    public TeamInvite GetPendingByEmail(long ownerUserId, string email) =>
        _context.TeamInvites.FirstOrDefault(i => i.OwnerUserId == ownerUserId
                                                 && i.Kind == (int)TeamInviteKind.Email
                                                 && i.Status == (int)TeamInviteStatus.Pending
                                                 && i.Email == email);

    public IList<TeamInvite> ListPendingForEmail(string email, DateTime now) =>
        _context.TeamInvites
            .Include(i => i.Owner)
            .Where(i => i.Kind == (int)TeamInviteKind.Email
                        && i.Status == (int)TeamInviteStatus.Pending
                        && i.Email == email
                        && i.ExpiresAt > now)
            .OrderByDescending(i => i.CreatedAt)
            .ThenByDescending(i => i.TeamInviteId)
            .ToList();

    public int CountEmailInvitesSince(long ownerUserId, DateTime since) =>
        _context.TeamInvites.Count(i => i.OwnerUserId == ownerUserId
                                        && i.Kind == (int)TeamInviteKind.Email
                                        && i.CreatedAt >= since);

    public TeamInvite Insert(TeamInvite model)
    {
        _context.TeamInvites.Add(model);
        _context.SaveChanges();
        return model;
    }

    public TeamInvite Update(TeamInvite model)
    {
        _context.TeamInvites.Update(model);
        _context.SaveChanges();
        return model;
    }
}
