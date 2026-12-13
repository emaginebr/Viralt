using Microsoft.EntityFrameworkCore;
using Viralt.Domain.Models;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Infra.Repository;

public class SavedCardRepository : ISavedCardRepository<UserSavedCard>
{
    private readonly ViraltContext _context;

    public SavedCardRepository(ViraltContext context)
    {
        _context = context;
    }

    public async Task<UserSavedCard> GetByUserAsync(long userId) =>
        await _context.UserSavedCards.FirstOrDefaultAsync(x => x.UserId == userId);

    public async Task<UserSavedCard> UpsertAsync(UserSavedCard model)
    {
        var current = await _context.UserSavedCards.FirstOrDefaultAsync(x => x.UserId == model.UserId);
        if (current == null)
        {
            _context.UserSavedCards.Add(model);
            await _context.SaveChangesAsync();
            return model;
        }

        current.GatewayCustomerId = model.GatewayCustomerId;
        current.TokenEncrypted = model.TokenEncrypted;
        current.Brand = model.Brand;
        current.Last4 = model.Last4;
        current.UpdatedAt = model.UpdatedAt;
        await _context.SaveChangesAsync();
        return current;
    }

    public async Task<bool> DeleteByUserAsync(long userId)
    {
        var rows = await _context.UserSavedCards.Where(x => x.UserId == userId).ExecuteDeleteAsync();
        return rows > 0;
    }
}
