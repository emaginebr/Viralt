namespace Viralt.Infra.Interfaces.Repository;

/// <summary>E-mail confirmation tokens (<c>email_confirmation_tokens</c>, feature 010).</summary>
public interface IEmailConfirmationTokenRepository<TModel> where TModel : class
{
    Task<TModel> GetByTokenHashAsync(string tokenHash);
    /// <summary>Tokens of the organizer that are neither used nor expired at <paramref name="now"/>.</summary>
    Task<List<TModel>> ListActiveByUserAsync(long userId, DateTime now);
    /// <summary>Tokens of the participant that are neither used nor expired at <paramref name="now"/>.</summary>
    Task<List<TModel>> ListActiveByClientAsync(long clientId, DateTime now);
    Task<TModel> InsertAsync(TModel model);
    Task<TModel> UpdateAsync(TModel model);
}
