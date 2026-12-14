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
    /// <summary>
    /// Feature 015 (performance, research R3): approved completions (<c>status = 1</c>) of the entries
    /// of <paramref name="campaignId"/> by participants that are not disqualified, grouped by entry in
    /// a single query: number of completions, sum of the points earned and distinct participants.
    /// Completions of deleted entries (<c>entry_id</c> null) and entries without completions are not returned.
    /// </summary>
    IReadOnlyList<(long EntryId, int Completions, long Points, int Participants)> SummarizeApprovedCompletions(long campaignId);
    /// <summary>
    /// Feature 018 (dashboard, research R5): approved completions (<c>status = 1</c>) by participants that are
    /// not disqualified, of the entries of the campaigns, completed at or after <paramref name="sinceUtc"/>,
    /// grouped by action type in one query: completions, sum of points, distinct participants and distinct campaigns.
    /// Completions of deleted entries are not returned.
    /// </summary>
    IReadOnlyList<(int EntryType, int Completions, long Points, int Participants, int Campaigns)> SummarizeApprovedCompletionsByType(
        IReadOnlyCollection<long> campaignIds, DateTime sinceUtc);
    TModel Insert(TModel model);
    TModel Update(TModel model);
    void Delete(long entryId);
}
