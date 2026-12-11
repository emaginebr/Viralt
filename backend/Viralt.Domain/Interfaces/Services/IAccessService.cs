using Viralt.Domain.Models;
using Viralt.DTO.Access;

namespace Viralt.Domain.Interfaces.Services;

/// <summary>
/// Central access check of feature 016 (research R2, contracts/access-matrix.md). Roles on a brand:
/// owner (<c>brands.user_id</c>), writer (member of the owner's team with a write permission on the
/// brand), reader (member without permission), none. Campaigns take the role of their brand (owner =
/// <c>campaigns.user_id</c>, always the brand owner).
/// <list type="bullet">
/// <item>none → <c>NotFoundException</c> with the usual code of the entity (never reveals existence);</item>
/// <item>reader in a Write/PersonalData action → <c>ForbiddenException(ACCESS_WRITE_REQUIRED)</c>;</item>
/// <item>non owner in an Owner action → <c>ForbiddenException(ACCESS_OWNER_REQUIRED)</c>.</item>
/// </list>
/// Permissions are never cached (immediate effect); only the confirmed e-mail is (30 s).
/// </summary>
public interface IAccessService
{
    /// <summary>True when the account e-mail is confirmed (database, cached 30 s per user).</summary>
    Task<bool> IsEmailConfirmedAsync(long userId);

    /// <summary>Unconfirmed account → <c>ForbiddenException(EMAIL_NOT_CONFIRMED)</c>.</summary>
    void EnsureEmailConfirmed(long userId);

    /// <summary>Role of <paramref name="userId"/> on the brand (<see cref="BrandRole.None"/> when it does not exist).</summary>
    BrandRole GetBrandRole(long brandId, long userId);

    /// <summary>Role of <paramref name="userId"/> on a loaded brand.</summary>
    BrandRole GetBrandRole(Brand brand, long userId);

    /// <summary>Role of <paramref name="userId"/> on a loaded campaign (role of its brand; legacy campaign without brand: owner or reader).</summary>
    BrandRole GetCampaignRole(Campaign campaign, long userId);

    /// <summary>The brand when <paramref name="userId"/> has <paramref name="level"/> on it; throws otherwise.</summary>
    Brand RequireBrand(long brandId, long userId, AccessLevel level);

    /// <summary>The campaign when <paramref name="userId"/> has <paramref name="level"/> on it; throws otherwise.</summary>
    Campaign RequireCampaign(long campaignId, long userId, AccessLevel level);

    /// <summary>
    /// Same as <see cref="RequireCampaign(long, long, AccessLevel)"/> with a custom 404 (e.g. the prize,
    /// field or winner of the campaign: a child of a campaign without access answers as missing).
    /// </summary>
    Campaign RequireCampaign(long campaignId, long userId, AccessLevel level, Func<Exception> notFound);

    /// <summary>Throws when <paramref name="role"/> is not enough for <paramref name="level"/> (none → <paramref name="notFound"/>).</summary>
    void Require(BrandRole role, AccessLevel level, Func<Exception> notFound);

    /// <summary>
    /// The user plus the owners of the teams the user belongs to (lists and admin GraphQL), computed once
    /// per request. Unconfirmed account → <c>ForbiddenException(EMAIL_NOT_CONFIRMED)</c>.
    /// </summary>
    IReadOnlyList<long> ReadableOwnerIds(long userId);

    /// <summary><c>{ role, canWrite, canViewPersonalData }</c>; null for <see cref="BrandRole.None"/>.</summary>
    AccessInfo ToAccessInfo(BrandRole role);

    /// <summary><c>{ userId, name }</c> of a brand/campaign owner (names cached per request).</summary>
    OwnerInfo ToOwnerInfo(long ownerUserId);
}
