namespace Viralt.Infra.Interfaces.Repository;

/// <summary>Team invites (<c>team_invites</c>, feature 016). Reads load the owner user.</summary>
public interface ITeamInviteRepository<TModel> where TModel : class
{
    /// <summary>Invite by the SHA-256 of its value (unique index), whatever its status.</summary>
    TModel GetByHash(string tokenHash);

    TModel GetById(long inviteId);

    /// <summary>Invites of the owner with stored status pending created since <paramref name="since"/>, newest first.</summary>
    IList<TModel> ListPendingByOwner(long ownerUserId, DateTime since);

    /// <summary>Stored-pending e-mail invite of the owner for <paramref name="email"/> (normalized), or null.</summary>
    TModel GetPendingByEmail(long ownerUserId, string email);

    /// <summary>
    /// Stored-pending, not expired e-mail invites addressed to <paramref name="email"/> (normalized), of any
    /// owner, with the owner loaded, newest first.
    /// </summary>
    IList<TModel> ListPendingForEmail(string email, DateTime now);

    /// <summary>E-mail invites created by the owner since <paramref name="since"/> (anti-abuse limit).</summary>
    int CountEmailInvitesSince(long ownerUserId, DateTime since);

    TModel Insert(TModel model);

    TModel Update(TModel model);
}
