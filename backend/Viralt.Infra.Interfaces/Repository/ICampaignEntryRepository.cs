namespace Viralt.Infra.Interfaces.Repository;

public interface ICampaignEntryRepository<TModel> where TModel : class
{
    TModel GetById(long entryId);
    IEnumerable<TModel> ListEntries(long campaignId);
    /// <summary>
    /// Feature 011 (research R9): completions (<c>client_entries</c>) of the entries of
    /// <paramref name="campaignId"/> grouped by entry and moderation status, in a single grouped query.
    /// Entries without completions are not returned.
    /// </summary>
    IReadOnlyList<(long EntryId, int Status, int Count)> CountCompletionsByStatus(long campaignId);
    TModel Insert(TModel model);
    TModel Update(TModel model);
    void Delete(long entryId);
}
