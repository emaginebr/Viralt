using Microsoft.EntityFrameworkCore;
using Viralt.Domain.Models;
using Viralt.Infra.Context;
using Viralt.Infra.Repository;

namespace Viralt.Tests.Infra.Repository;

/// <summary>
/// Feature 016 — <see cref="TeamInviteRepository.ListPendingForEmail"/> over EF InMemory: only e-mail invites,
/// pending, for exactly the (normalized) address, not expired (<c>expiresAt &gt; now</c>), newest first, with the
/// owner loaded. Exclusion of the own team / joined teams is the service's job (TeamInviteServiceTests).
/// </summary>
public class TeamInviteRepositoryTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 11, 15, 0, 0);
    private readonly ViraltContext _context;
    private readonly TeamInviteRepository _sut;
    private long _next = 1;

    public TeamInviteRepositoryTests()
    {
        _context = new ViraltContext(new DbContextOptionsBuilder<ViraltContext>()
            .UseInMemoryDatabase($"viralt-team-invite-{Guid.NewGuid():N}").Options);
        _sut = new TeamInviteRepository(_context);
        AddUser(1, "Dona Marta", "dono@example.com");
        AddUser(2, "Bruno", "bruno@example.com");
    }

    public void Dispose() => _context.Dispose();

    private void AddUser(long id, string name, string email)
    {
        _context.Users.Add(new User { UserId = id, Name = name, Email = email, PasswordHash = "x", IsActive = true, CreatedAt = Now });
        _context.SaveChanges();
    }

    private TeamInvite Add(long ownerId, TeamInviteKind kind, string email, DateTime? createdAt = null,
        DateTime? expiresAt = null, TeamInviteStatus status = TeamInviteStatus.Pending)
    {
        var (invite, _) = TeamInvite.Create(ownerId, kind, email, null, expiresAt ?? Now.AddDays(7), createdAt ?? Now);
        invite.TeamInviteId = _next++;
        invite.Status = (int)status;
        _context.TeamInvites.Add(invite);
        _context.SaveChanges();
        return invite;
    }

    [Fact]
    public void ListPendingForEmail_ShouldReturnOnlyPendingNotExpiredEmailInvitesForTheAddress_NewestFirst()
    {
        var older = Add(1, TeamInviteKind.Email, "ana@example.com", createdAt: Now.AddDays(-3));
        var newer = Add(2, TeamInviteKind.Email, "ana@example.com", createdAt: Now.AddDays(-1));
        var sameTimeHigherId = Add(1, TeamInviteKind.Email, "ana@example.com", createdAt: Now.AddDays(-1));
        Add(1, TeamInviteKind.Link, null);
        Add(1, TeamInviteKind.Email, "bruno@example.com");
        Add(1, TeamInviteKind.Email, "ana@example.com", expiresAt: Now);                  // expires exactly now
        Add(1, TeamInviteKind.Email, "ana@example.com", expiresAt: Now.AddDays(-1));
        Add(1, TeamInviteKind.Email, "ana@example.com", status: TeamInviteStatus.Revoked);
        Add(1, TeamInviteKind.Email, "ana@example.com", status: TeamInviteStatus.Accepted);

        var result = _sut.ListPendingForEmail("ana@example.com", Now);

        Assert.Equal(new[] { sameTimeHigherId.TeamInviteId, newer.TeamInviteId, older.TeamInviteId },
            result.Select(i => i.TeamInviteId));
    }

    [Fact]
    public void ListPendingForEmail_ShouldLoadTheOwner()
    {
        Add(2, TeamInviteKind.Email, "ana@example.com");
        _context.ChangeTracker.Clear();

        var invite = Assert.Single(_sut.ListPendingForEmail("ana@example.com", Now));

        Assert.NotNull(invite.Owner);
        Assert.Equal("Bruno", invite.Owner.Name);
    }

    [Fact]
    public void ListPendingForEmail_ShouldCompareTheStoredNormalizedAddressExactly()
    {
        Add(1, TeamInviteKind.Email, "ana@example.com");

        Assert.Empty(_sut.ListPendingForEmail("ana@example.org", Now));
        Assert.Empty(_sut.ListPendingForEmail("", Now));
    }
}
