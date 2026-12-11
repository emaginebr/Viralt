using Moq;
using Viralt.Domain.Interfaces.Services;

namespace Viralt.Tests.Helpers;

/// <summary>
/// <see cref="IAccessService"/> for tests that predate teams (feature 016): confirmed account, no team
/// membership, so the admin GraphQL scope is only the user's own campaigns.
/// </summary>
public static class OwnOnlyAccessService
{
    public static IAccessService Create() => Mock().Object;

    public static Mock<IAccessService> Mock()
    {
        var mock = new Mock<IAccessService>();
        mock.Setup(a => a.ReadableOwnerIds(It.IsAny<long>())).Returns((long userId) => new[] { userId });
        mock.Setup(a => a.IsEmailConfirmedAsync(It.IsAny<long>())).ReturnsAsync(true);
        return mock;
    }
}
