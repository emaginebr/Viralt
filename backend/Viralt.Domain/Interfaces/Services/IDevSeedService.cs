namespace Viralt.Domain.Interfaces.Services;

/// <summary>
/// Development-only seed (T040) for the panel accessibility audit. Idempotent: running it again
/// only creates what is missing.
/// </summary>
public interface IDevSeedService
{
    Task<DevSeedResult> SeedAsync();
}

public class DevSeedResult
{
    public long UserId { get; set; }
    public long CampaignId { get; set; }
    public string CampaignSlug { get; set; }
    public int Prizes { get; set; }
    public int Entries { get; set; }
    public int Participants { get; set; }
    public int Submissions { get; set; }
    public int Winners { get; set; }
}
