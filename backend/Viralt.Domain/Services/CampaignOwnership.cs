using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.DTO.Access;

namespace Viralt.Domain.Services;

/// <summary>
/// Campaign access by level (feature 016, contracts/access-matrix.md), delegated to
/// <see cref="IAccessService"/>. A campaign that does not exist and a campaign the user cannot read
/// produce the very same <see cref="NotFoundException"/> (existence never revealed); a team reader in a
/// write/personal-data action gets 403 <c>ACCESS_WRITE_REQUIRED</c>.
/// </summary>
public static class CampaignOwnership
{
    public const string CAMPAIGN_NOT_FOUND = "Campanha não encontrada";

    /// <summary>The campaign when the user has <paramref name="level"/> on it; 404 / 403 otherwise.</summary>
    public static Campaign GetCampaign(this IAccessService access, long campaignId, long userId, AccessLevel level) =>
        access.RequireCampaign(campaignId, userId, level);

    /// <summary>
    /// Campaign of a child record (prize, field, entry, winner…): a missing child (<paramref name="campaignId"/>
    /// null) or a campaign without access → <paramref name="notFound"/>; reader in a write action → 403.
    /// </summary>
    public static Campaign GetCampaignOf(this IAccessService access, long? campaignId, long userId, AccessLevel level, Func<Exception> notFound)
    {
        if (!campaignId.HasValue)
            throw notFound();
        return access.RequireCampaign(campaignId.Value, userId, level, notFound);
    }
}
