namespace Viralt.Infra.Interfaces.Repository;

/// <summary>Completions of entries by participants (<c>client_entries</c>, keyed by <c>client_entry_id</c>).</summary>
public interface IClientEntryRepository<TModel> where TModel : class
{
    TModel GetById(long clientEntryId);
    /// <summary>Every completion of the participant (several rows per daily entry).</summary>
    IEnumerable<TModel> ListByClient(long clientId);
    /// <summary>Completions of one entry by one participant, most recent first.</summary>
    IEnumerable<TModel> ListByClientAndEntry(long clientId, long entryId);
    TModel Insert(TModel model);
    /// <summary>
    /// Inserts the completion and adds <paramref name="pointsToAdd"/> to the participant's
    /// <c>clients.total_entries</c> in a single <c>SaveChanges</c> (both or neither are persisted).
    /// </summary>
    TModel InsertAndCredit(TModel model, int pointsToAdd);
    /// <summary>
    /// Completions with a non-empty <c>entry_value</c> of the entries of <paramref name="campaignId"/>
    /// whose <c>entry_type</c> is in <paramref name="entryTypes"/>, with the entry loaded, ordered by
    /// participant and completion date.
    /// </summary>
    Task<IReadOnlyList<TModel>> ListAnswersByCampaignAsync(long campaignId, IReadOnlyCollection<int> entryTypes);
    TModel Update(TModel model);
    void Delete(long clientEntryId);
}
