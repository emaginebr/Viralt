namespace Viralt.Infra.Interfaces.Repository;

/// <summary>Saved card of the accounts (<c>user_saved_cards</c>, one per user, feature 017).</summary>
public interface ISavedCardRepository<TModel> where TModel : class
{
    Task<TModel> GetByUserAsync(long userId);

    /// <summary>Inserts or replaces (UPSERT by <c>user_id</c>) the card of the account.</summary>
    Task<TModel> UpsertAsync(TModel model);

    /// <summary>Deletes the card of the account (the token does not stay); false when there was none.</summary>
    Task<bool> DeleteByUserAsync(long userId);
}
