using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

/// <summary>
/// Rules of <c>complete-entry</c> (contracts/entry-methods-api.md §4), evaluated in this order:
/// participant → entry of the same campaign → campaign open → type enabled → mandatory entries
/// first → unlock by points → once / once per calendar day in the campaign time zone. The
/// completion row and the participant's new total are written in a single <c>SaveChanges</c>.
/// </summary>
public class EntryCompletionService : IEntryCompletionService
{
    public const string DEFAULT_TIME_ZONE = "America/Sao_Paulo";

    /// <summary><c>campaigns.status</c> values that close a campaign: 3 Ended, 4 Paused, 5 Archived.</summary>
    public static readonly IReadOnlySet<int> CLOSED_STATUSES = new HashSet<int> { 3, 4, 5 };

    public const string MSG_INVALID_REQUEST = "Request body is empty";
    public const string MSG_CLIENT_NOT_FOUND = "Client not found";
    public const string MSG_ENTRY_NOT_FOUND = "Entry not found";
    public const string MSG_CAMPAIGN_CLOSED = "Campaign is not open";
    public const string MSG_ENTRY_TYPE_UNAVAILABLE = "Entry type is not available";
    public const string MSG_MANDATORY_PENDING = "Complete the mandatory entries first";
    public const string MSG_LOCKED = "Entry is locked";
    public const string MSG_ALREADY_COMPLETED = "Entry already completed";
    public const string MSG_ALREADY_COMPLETED_TODAY = "Daily entry already completed today";

    private readonly IClientRepository<Client> _clientRepository;
    private readonly ICampaignEntryRepository<CampaignEntry> _entryRepository;
    private readonly ICampaignRepository<Campaign> _campaignRepository;
    private readonly IClientEntryRepository<ClientEntry> _clientEntryRepository;
    private readonly TimeProvider _timeProvider;

    public EntryCompletionService(
        IClientRepository<Client> clientRepository,
        ICampaignEntryRepository<CampaignEntry> entryRepository,
        ICampaignRepository<Campaign> campaignRepository,
        IClientEntryRepository<ClientEntry> clientEntryRepository,
        TimeProvider timeProvider = null)
    {
        _clientRepository = clientRepository;
        _entryRepository = entryRepository;
        _campaignRepository = campaignRepository;
        _clientEntryRepository = clientEntryRepository;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>Refusal for a missing request body (checked by the caller before <see cref="Complete"/>).</summary>
    public static EntryCompletionResult InvalidRequest() =>
        EntryCompletionResult.Refuse(EntryCompletionCodes.INVALID_REQUEST, MSG_INVALID_REQUEST);

    public EntryCompletionResult Complete(string token, long entryId, string entryValue)
    {
        // 1. Participant, by the secret token only. A blank token would match rows without token.
        var client = string.IsNullOrWhiteSpace(token) ? null : _clientRepository.GetByToken(token);
        if (client == null)
            return EntryCompletionResult.Refuse(EntryCompletionCodes.CLIENT_NOT_FOUND, MSG_CLIENT_NOT_FOUND);

        // 2. Entry of the participant's campaign (an entry of another campaign looks missing).
        var entry = _entryRepository.GetById(entryId);
        if (entry == null || entry.CampaignId != client.CampaignId)
            return EntryCompletionResult.Refuse(EntryCompletionCodes.ENTRY_NOT_FOUND, MSG_ENTRY_NOT_FOUND);

        // 3. Campaign published, not ended/paused/archived and inside its period.
        var now = DbClock.UtcNow(_timeProvider);
        var campaign = _campaignRepository.GetById(client.CampaignId);
        if (!IsOpen(campaign, now))
            return EntryCompletionResult.Refuse(EntryCompletionCodes.CAMPAIGN_CLOSED, MSG_CAMPAIGN_CLOSED);

        // 4. Only enabled action types can be completed.
        if (!EntryActionTypes.IsEnabled(entry.EntryType))
            return EntryCompletionResult.Refuse(EntryCompletionCodes.ENTRY_TYPE_UNAVAILABLE, MSG_ENTRY_TYPE_UNAVAILABLE);

        var completions = _clientEntryRepository.ListByClient(client.ClientId).ToList();

        // 5. While a mandatory entry is pending, only mandatory entries are available. Mandatory
        //    entries of a disabled type cannot be completed, so they do not block the others.
        if (!entry.Mandatory && HasPendingMandatory(campaign.CampaignId, completions))
            return EntryCompletionResult.Refuse(EntryCompletionCodes.MANDATORY_PENDING, MSG_MANDATORY_PENDING);

        // 6. Unlock by points already earned.
        if (client.TotalEntries < entry.UnlockAfterPoints)
            return EntryCompletionResult.Refuse(EntryCompletionCodes.LOCKED, MSG_LOCKED,
                entry.UnlockAfterPoints - client.TotalEntries);

        // 7. Once, or once per calendar day in the campaign time zone.
        var previous = completions.Where(c => c.EntryId == entry.EntryId).ToList();
        if (previous.Count > 0)
        {
            if (!entry.Daily)
                return EntryCompletionResult.Refuse(EntryCompletionCodes.ALREADY_COMPLETED, MSG_ALREADY_COMPLETED);

            var timeZone = ResolveTimeZone(campaign.Timezone);
            var today = LocalDate(now, timeZone);
            if (previous.Any(c => LocalDate(c.CompletedAt, timeZone) == today))
                return EntryCompletionResult.Refuse(EntryCompletionCodes.ALREADY_COMPLETED_TODAY, MSG_ALREADY_COMPLETED_TODAY);
        }

        var points = entry.Entries;
        // Computed before the insert: the repository may credit the very same tracked instance.
        var newTotal = client.TotalEntries + points;
        var completion = new ClientEntry
        {
            ClientId = client.ClientId,
            EntryId = entry.EntryId,
            Status = 1,
            EntryValue = entryValue,
            CompletedAt = now,
            EntriesEarned = points,
            Verified = false
        };

        // Completion row + clients.total_entries in one SaveChanges.
        _clientEntryRepository.InsertAndCredit(completion, points);

        return EntryCompletionResult.Success(points, newTotal, now);
    }

    /// <summary>Published, not ended/paused/archived, and <paramref name="nowUtc"/> inside StartTime/EndTime.</summary>
    public static bool IsOpen(Campaign campaign, DateTime nowUtc)
    {
        if (campaign == null || !campaign.IsPublished || CLOSED_STATUSES.Contains(campaign.Status))
            return false;
        if (campaign.StartTime.HasValue && nowUtc < campaign.StartTime.Value)
            return false;
        if (campaign.EndTime.HasValue && nowUtc > campaign.EndTime.Value)
            return false;
        return true;
    }

    private bool HasPendingMandatory(long campaignId, IReadOnlyCollection<ClientEntry> completions)
    {
        var done = completions.Where(c => c.EntryId.HasValue).Select(c => c.EntryId.Value).ToHashSet();
        return _entryRepository.ListEntries(campaignId)
            .Any(e => e.Mandatory && EntryActionTypes.IsEnabled(e.EntryType) && !done.Contains(e.EntryId));
    }

    /// <summary>
    /// IANA time zone of the campaign; blank or unknown falls back to <see cref="DEFAULT_TIME_ZONE"/>
    /// (and to UTC if even that one is missing on the host).
    /// </summary>
    public static TimeZoneInfo ResolveTimeZone(string timeZoneId)
    {
        if (TryFindTimeZone(timeZoneId, out var timeZone) || TryFindTimeZone(DEFAULT_TIME_ZONE, out timeZone))
            return timeZone;
        return TimeZoneInfo.Utc;
    }

    /// <summary>Calendar date, in <paramref name="timeZone"/>, of a stored UTC wall-clock value.</summary>
    public static DateOnly LocalDate(DateTime utc, TimeZoneInfo timeZone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), timeZone));

    private static bool TryFindTimeZone(string timeZoneId, out TimeZoneInfo timeZone)
    {
        timeZone = null;
        if (string.IsNullOrWhiteSpace(timeZoneId))
            return false;
        try
        {
            timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId.Trim());
            return true;
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException
                                   or ArgumentException or System.Security.SecurityException)
        {
            return false;
        }
    }
}
