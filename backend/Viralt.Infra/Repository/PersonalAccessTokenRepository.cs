using Microsoft.EntityFrameworkCore;
using Viralt.Domain.Models;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Infra.Repository;

public class PersonalAccessTokenRepository : IPersonalAccessTokenRepository<PersonalAccessToken>
{
    private readonly ViraltContext _context;

    public PersonalAccessTokenRepository(ViraltContext context)
    {
        _context = context;
    }

    public async Task<PersonalAccessToken> GetByHashAsync(string tokenHash)
    {
        return await _context.PersonalAccessTokens.FirstOrDefaultAsync(x => x.TokenHash == tokenHash);
    }

    public async Task<PersonalAccessToken> GetByIdAsync(long patId)
    {
        return await _context.PersonalAccessTokens.FirstOrDefaultAsync(x => x.PatId == patId);
    }

    public async Task<List<PersonalAccessToken>> ListByUserAsync(long userId)
    {
        return await _context.PersonalAccessTokens
            .Where(x => x.UserId == userId)
            .OrderByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.PatId)
            .ToListAsync();
    }

    public async Task<int> CountActiveByUserAsync(long userId, DateTime now)
    {
        return await _context.PersonalAccessTokens
            .CountAsync(x => x.UserId == userId && x.RevokedAt == null && x.ExpiresAt > now);
    }

    public async Task<PersonalAccessToken> InsertAsync(PersonalAccessToken model)
    {
        _context.PersonalAccessTokens.Add(model);
        await _context.SaveChangesAsync();
        return model;
    }

    public async Task<bool> RevokeAsync(long patId, long userId, DateTime now)
    {
        var token = await _context.PersonalAccessTokens.FirstOrDefaultAsync(x => x.PatId == patId && x.UserId == userId);
        if (token == null)
            return false;
        if (!token.IsRevoked)
        {
            token.Revoke(now);
            await _context.SaveChangesAsync();
        }
        return true;
    }

    public async Task<bool> TouchLastUsedAsync(long patId, DateTime now, TimeSpan resolution)
    {
        var threshold = now - resolution;
        var rows = await _context.PersonalAccessTokens
            .Where(x => x.PatId == patId && (x.LastUsedAt == null || x.LastUsedAt < threshold))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.LastUsedAt, now));
        return rows > 0;
    }

    public async Task<List<PersonalAccessToken>> ListPendingExpiryNoticeAsync(DateTime now, DateTime until, TimeSpan minLifetime)
    {
        var minLifetimeDays = minLifetime.TotalDays;
        return await _context.PersonalAccessTokens
            .Where(x => x.RevokedAt == null
                        && x.ExpiryNoticeSentAt == null
                        && x.ExpiresAt > now
                        && x.ExpiresAt <= until
                        // Short-lived token (created already expiring soon): no notice (research R8).
                        && x.ExpiresAt > x.CreatedAt.AddDays(minLifetimeDays))
            .OrderBy(x => x.ExpiresAt)
            .ToListAsync();
    }

    public async Task<bool> TryMarkExpiryNoticeAsync(long patId, DateTime now)
    {
        var rows = await _context.PersonalAccessTokens
            .Where(x => x.PatId == patId && x.ExpiryNoticeSentAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.ExpiryNoticeSentAt, now));
        return rows > 0;
    }
}
