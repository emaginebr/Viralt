using Microsoft.EntityFrameworkCore;
using Viralt.Domain.Models;
using Viralt.DTO.Email;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Infra.Repository;

public class EmailConfirmationTokenRepository : IEmailConfirmationTokenRepository<EmailConfirmationToken>
{
    private readonly ViraltContext _context;

    public EmailConfirmationTokenRepository(ViraltContext context)
    {
        _context = context;
    }

    public async Task<EmailConfirmationToken> GetByTokenHashAsync(string tokenHash)
    {
        return await _context.EmailConfirmationTokens.FirstOrDefaultAsync(x => x.TokenHash == tokenHash);
    }

    public async Task<List<EmailConfirmationToken>> ListActiveByUserAsync(long userId, DateTime now)
    {
        return await _context.EmailConfirmationTokens
            .Where(x => x.Purpose == (int)EmailConfirmationPurpose.Account && x.UserId == userId
                        && x.UsedAt == null && x.ExpiresAt > now)
            .ToListAsync();
    }

    public async Task<List<EmailConfirmationToken>> ListActiveByClientAsync(long clientId, DateTime now)
    {
        return await _context.EmailConfirmationTokens
            .Where(x => x.Purpose == (int)EmailConfirmationPurpose.Participant && x.ClientId == clientId
                        && x.UsedAt == null && x.ExpiresAt > now)
            .ToListAsync();
    }

    public async Task<EmailConfirmationToken> InsertAsync(EmailConfirmationToken model)
    {
        _context.EmailConfirmationTokens.Add(model);
        await _context.SaveChangesAsync();
        return model;
    }

    public async Task<EmailConfirmationToken> UpdateAsync(EmailConfirmationToken model)
    {
        var existing = await _context.EmailConfirmationTokens.FindAsync(model.TokenId)
            ?? throw new KeyNotFoundException($"EmailConfirmationToken {model.TokenId} not found.");

        if (!ReferenceEquals(existing, model))
            _context.Entry(existing).CurrentValues.SetValues(model);
        await _context.SaveChangesAsync();
        return existing;
    }
}
