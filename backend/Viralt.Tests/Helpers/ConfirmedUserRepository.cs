using Moq;
using Viralt.Domain.Models;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Tests.Helpers;

/// <summary>
/// User repository mock where every organizer has a confirmed e-mail: creating campaigns requires it
/// (<c>EMAIL_NOT_CONFIRMED</c>), so tests about other rules start from an allowed organizer.
/// </summary>
public static class ConfirmedUserRepository
{
    public static IUserRepository<User> Create() => Mock().Object;

    public static Mock<IUserRepository<User>> Mock()
    {
        var mock = new Mock<IUserRepository<User>>();
        mock.Setup(r => r.GetByIdAsync(It.IsAny<long>()))
            .ReturnsAsync((long id) => new User { UserId = id, Email = $"user{id}@viralt.local", EmailConfirmedAt = new DateTime(2026, 1, 1) });
        return mock;
    }
}
