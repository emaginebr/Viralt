namespace Viralt.Domain.Models;

/// <summary>
/// Saved card of the account (table <c>user_saved_cards</c>, feature 017, FR-007): only the provider
/// token encrypted with AES-GCM, the brand and the last 4 digits; one per user (unique index). Changing the
/// CPF/CNPJ deletes it (the token belongs to the provider customer).
/// </summary>
public class UserSavedCard
{
    public long SavedCardId { get; set; }
    public long UserId { get; set; }
    /// <summary>Provider customer that generated the token (the token only works with it).</summary>
    public string GatewayCustomerId { get; set; }
    public string TokenEncrypted { get; set; }
    public string Brand { get; set; }
    public string Last4 { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public virtual User User { get; set; }
}
