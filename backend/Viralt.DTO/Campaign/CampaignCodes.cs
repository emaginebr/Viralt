namespace Viralt.DTO.Campaign;

/// <summary>Machine-readable codes of the organizer campaign routes.</summary>
public static class CampaignCodes
{
    /// <summary>
    /// 403: the organizer has not confirmed the account e-mail (<c>users.email_confirmed_at</c> null) and
    /// tried to create a campaign (<c>POST api/Campaign/insert</c> or <c>POST api/Campaign/duplicate/{id}</c>).
    /// </summary>
    public const string EMAIL_NOT_CONFIRMED = "EMAIL_NOT_CONFIRMED";

    /// <summary>409 (feature 020): an archived campaign (status 5) cannot be ended (<c>POST api/Campaign/end/{id}</c>).</summary>
    public const string CAMPAIGN_ARCHIVED = "CAMPAIGN_ARCHIVED";
}
