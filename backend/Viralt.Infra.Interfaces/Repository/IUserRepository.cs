namespace Viralt.Infra.Interfaces.Repository;

public interface IUserRepository<TModel> where TModel : class
{
    Task<TModel> GetByIdAsync(long userId);
    /// <summary>Looks up by the normalized (trimmed, lower-case) e-mail.</summary>
    Task<TModel> GetByEmailAsync(string email);
    /// <summary>True when another account (other than <paramref name="exceptUserId"/>) already uses the e-mail.</summary>
    Task<bool> ExistsEmailAsync(string email, long? exceptUserId = null);
    Task<TModel> InsertAsync(TModel model);
    Task<TModel> UpdateAsync(TModel model);
}
