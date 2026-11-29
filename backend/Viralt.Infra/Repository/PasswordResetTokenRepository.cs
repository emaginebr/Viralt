using Microsoft.EntityFrameworkCore;
using Viralt.Domain.Models;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Infra.Repository;

public class PasswordResetTokenRepository : IPasswordResetTokenRepository<PasswordResetToken>
{
    private readonly ViraltContext _context;

    public PasswordResetTokenRepository(ViraltContext context)
    {
        _context = context;
    }

    public async Task<PasswordResetToken> GetByTokenHashAsync(string tokenHash)
    {
        return await _context.PasswordResetTokens.FirstOrDefaultAsync(x => x.TokenHash == tokenHash);
    }

    public async Task<List<PasswordResetToken>> ListActiveByUserAsync(long userId, DateTime now)
    {
        return await _context.PasswordResetTokens
            .Where(x => x.UserId == userId && x.UsedAt == null && x.ExpiresAt > now)
            .ToListAsync();
    }

    public async Task<PasswordResetToken> InsertAsync(PasswordResetToken model)
    {
        _context.PasswordResetTokens.Add(model);
        await _context.SaveChangesAsync();
        return model;
    }

    public async Task<PasswordResetToken> UpdateAsync(PasswordResetToken model)
    {
        var existing = await _context.PasswordResetTokens.FindAsync(model.PasswordResetTokenId)
            ?? throw new KeyNotFoundException($"PasswordResetToken {model.PasswordResetTokenId} not found.");

        if (!ReferenceEquals(existing, model))
            _context.Entry(existing).CurrentValues.SetValues(model);
        await _context.SaveChangesAsync();
        return existing;
    }
}
