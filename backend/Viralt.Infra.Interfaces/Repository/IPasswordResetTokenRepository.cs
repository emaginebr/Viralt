namespace Viralt.Infra.Interfaces.Repository;

public interface IPasswordResetTokenRepository<TModel> where TModel : class
{
    Task<TModel> GetByTokenHashAsync(string tokenHash);
    /// <summary>Tokens of the user that are neither used nor expired at <paramref name="now"/>.</summary>
    Task<List<TModel>> ListActiveByUserAsync(long userId, DateTime now);
    Task<TModel> InsertAsync(TModel model);
    Task<TModel> UpdateAsync(TModel model);
}
