using Viralt.Domain.Exceptions;
using Viralt.Domain.Models;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

/// <summary>Account rules shared by the services that create organizer resources (campaigns, brands).</summary>
public static class AccountRules
{
    /// <summary>
    /// Creating a campaign or a brand requires a confirmed account e-mail. Read from the database on
    /// every call (never from a token claim): the organizer may confirm after logging in.
    /// </summary>
    /// <exception cref="ForbiddenException">403 <c>EMAIL_NOT_CONFIRMED</c> with <paramref name="message"/>.</exception>
    public static void EnsureEmailConfirmed(IUserRepository<User> userRepository, long userId, string message)
    {
        var user = userRepository.GetByIdAsync(userId).GetAwaiter().GetResult();
        if (user == null || !user.EmailConfirmed)
            throw new ForbiddenException(message, CampaignCodes.EMAIL_NOT_CONFIRMED);
    }
}
