using Microsoft.EntityFrameworkCore;
using Viralt.Domain.Models;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Infra.Repository;

public class UserRepository : IUserRepository<User>
{
    private readonly ViraltContext _context;

    public UserRepository(ViraltContext context)
    {
        _context = context;
    }

    public async Task<User> GetByIdAsync(long userId)
    {
        return await _context.Users.FindAsync(userId);
    }

    public async Task<User> GetByEmailAsync(string email)
    {
        return await _context.Users.FirstOrDefaultAsync(x => x.Email == email);
    }

    public async Task<bool> ExistsEmailAsync(string email, long? exceptUserId = null)
    {
        return await _context.Users.AnyAsync(x =>
            x.Email == email && (!exceptUserId.HasValue || x.UserId != exceptUserId.Value));
    }

    public async Task<User> InsertAsync(User model)
    {
        _context.Users.Add(model);
        await _context.SaveChangesAsync();
        return model;
    }

    public async Task<User> UpdateAsync(User model)
    {
        var existing = await _context.Users.FindAsync(model.UserId)
            ?? throw new KeyNotFoundException($"User {model.UserId} not found.");

        if (!ReferenceEquals(existing, model))
            _context.Entry(existing).CurrentValues.SetValues(model);
        await _context.SaveChangesAsync();
        return existing;
    }
}
