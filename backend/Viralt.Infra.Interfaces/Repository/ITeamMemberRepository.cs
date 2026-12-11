namespace Viralt.Infra.Interfaces.Repository;

/// <summary>Members of the implicit teams (<c>team_members</c>, feature 016). Reads load owner and member users.</summary>
public interface ITeamMemberRepository<TModel> where TModel : class
{
    /// <summary>Members of the team of <paramref name="ownerUserId"/>, oldest first.</summary>
    IList<TModel> ListByOwner(long ownerUserId);

    /// <summary>Teams <paramref name="memberUserId"/> belongs to, oldest first.</summary>
    IList<TModel> ListByMember(long memberUserId);

    /// <summary>Owners of the teams <paramref name="memberUserId"/> belongs to.</summary>
    IList<long> ListOwnerIdsByMember(long memberUserId);

    TModel Get(long ownerUserId, long memberUserId);

    bool Exists(long ownerUserId, long memberUserId);

    int CountByOwner(long ownerUserId);

    TModel Insert(TModel model);

    /// <summary>
    /// Removes the membership and the write permissions of the member on the brands of the owner in a
    /// single save. False when the membership does not exist.
    /// </summary>
    bool Remove(long ownerUserId, long memberUserId);
}
