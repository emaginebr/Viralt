using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Caching.Memory;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

/// <summary>
/// Rules of <c>complete-entry</c> (contracts/entry-methods-api.md §4), evaluated in this order:
/// participant → entry of the same campaign → campaign open → type enabled → mandatory entries
/// first → unlock by points → once / once per calendar day in the campaign time zone → per-type
/// answer check (feature 008: secret code, bonus question, crypto wallet). Link actions, custom
/// action and add-to-calendar are completed on the honor system and ignore <c>entryValue</c>. The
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
    public const string MSG_TOO_MANY_ATTEMPTS = "Too many wrong codes. Try again later";
    public const string MSG_WRONG_CODE = "Wrong code";
    public const string MSG_INVALID_ANSWER = "Answer must have between 1 and 300 characters";
    public const string MSG_INVALID_WALLET = "Invalid wallet address";

    /// <summary>Wrong secret codes in a row, per (participant, entry), that trigger the block.</summary>
    public const int SECRET_CODE_MAX_FAILURES = 5;
    /// <summary>Block after <see cref="SECRET_CODE_MAX_FAILURES"/>; also how long a failure streak is remembered.</summary>
    public static readonly TimeSpan SECRET_CODE_BLOCK_DURATION = TimeSpan.FromMinutes(10);
    public const int ANSWER_MAX_LENGTH = 300;
    public const int WALLET_MIN_LENGTH = 26;
    public const int WALLET_MAX_LENGTH = 128;
    private static readonly Regex WALLET_PATTERN = new("^[A-Za-z0-9:_-]+$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly object ATTEMPTS_LOCK = new();

    private readonly IClientRepository<Client> _clientRepository;
    private readonly ICampaignEntryRepository<CampaignEntry> _entryRepository;
    private readonly ICampaignRepository<Campaign> _campaignRepository;
    private readonly IClientEntryRepository<ClientEntry> _clientEntryRepository;
    private readonly TimeProvider _timeProvider;
    private readonly IMemoryCache _attemptsCache;

    /// <param name="memoryCache">
    /// Wrong secret code counter (singleton in DI, research R3). When omitted (unit tests), each
    /// service instance gets its own cache.
    /// </param>
    public EntryCompletionService(
        IClientRepository<Client> clientRepository,
        ICampaignEntryRepository<CampaignEntry> entryRepository,
        ICampaignRepository<Campaign> campaignRepository,
        IClientEntryRepository<ClientEntry> clientEntryRepository,
        TimeProvider timeProvider = null,
        IMemoryCache memoryCache = null)
    {
        _attemptsCache = memoryCache ?? new MemoryCache(new MemoryCacheOptions());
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

        // 4. Only enabled action types can be completed (a link action without its link, e.g. a
        //    legacy seed entry, is not offered by the public page and cannot be completed either).
        if (!IsCompletable(entry))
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

        // 8. Per-type answer check, right before writing (contracts/api.md).
        var refusal = CheckAnswer(client, entry, entryValue, out var storedValue);
        if (refusal != null)
            return refusal;

        var points = entry.Entries;
        // Computed before the insert: the repository may credit the very same tracked instance.
        var newTotal = client.TotalEntries + points;
        var completion = new ClientEntry
        {
            ClientId = client.ClientId,
            EntryId = entry.EntryId,
            Status = 1,
            // Only the answer types (7, 8, 22) keep the participant's value, trimmed.
            EntryValue = storedValue,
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

    /// <summary>Enabled type and, for link actions, a configured <c>targetUrl</c>.</summary>
    public static bool IsCompletable(CampaignEntry entry) =>
        entry != null
        && EntryActionTypes.IsEnabled(entry.EntryType)
        && (!EntryActionTypes.IsLink(entry.EntryType) || !string.IsNullOrWhiteSpace(entry.TargetUrl));

    private bool HasPendingMandatory(long campaignId, IReadOnlyCollection<ClientEntry> completions)
    {
        var done = completions.Where(c => c.EntryId.HasValue).Select(c => c.EntryId.Value).ToHashSet();
        return _entryRepository.ListEntries(campaignId)
            .Any(e => e.Mandatory && IsCompletable(e) && !done.Contains(e.EntryId));
    }

    /// <summary>
    /// Validates the participant's answer for the answer types and returns the value to store
    /// (<paramref name="storedValue"/>, trimmed; null for every other type). Null when accepted.
    /// </summary>
    private EntryCompletionResult CheckAnswer(Client client, CampaignEntry entry, string entryValue, out string storedValue)
    {
        storedValue = null;
        var answer = entryValue?.Trim() ?? string.Empty;

        switch ((EntryActionType)entry.EntryType)
        {
            case EntryActionType.SecretCode:
                var refusal = CheckSecretCode(client.ClientId, entry, answer);
                if (refusal != null)
                    return refusal;
                break;

            case EntryActionType.BonusFormField:
                if (answer.Length == 0 || answer.Length > ANSWER_MAX_LENGTH)
                    return EntryCompletionResult.Refuse(EntryCompletionCodes.INVALID_ANSWER, MSG_INVALID_ANSWER);
                break;

            case EntryActionType.CryptoWallet:
                if (!IsValidWallet(answer))
                    return EntryCompletionResult.Refuse(EntryCompletionCodes.INVALID_WALLET, MSG_INVALID_WALLET);
                break;

            default:
                // Honor system (link, custom action, add to calendar): entryValue is ignored.
                return null;
        }

        storedValue = answer;
        return null;
    }

    /// <summary>26–128 characters of <c>[A-Za-z0-9:_-]</c> (format only, research R4).</summary>
    public static bool IsValidWallet(string address) =>
        address != null
        && address.Length >= WALLET_MIN_LENGTH
        && address.Length <= WALLET_MAX_LENGTH
        && WALLET_PATTERN.IsMatch(address);

    /// <summary>
    /// Secret code (research R3): the block is checked before the comparison; a wrong code
    /// increments the streak of (participant, entry) and the 5th one blocks for 10 minutes
    /// (answered as <see cref="EntryCompletionCodes.TOO_MANY_ATTEMPTS"/>); a right code resets it.
    /// </summary>
    private EntryCompletionResult CheckSecretCode(long clientId, CampaignEntry entry, string answer)
    {
        var key = AttemptsKey(clientId, entry.EntryId);
        var nowUtc = _timeProvider.GetUtcNow();

        lock (ATTEMPTS_LOCK)
        {
            if (_attemptsCache.TryGetValue(key, out SecretCodeAttempts state) && state.BlockedUntil.HasValue)
            {
                if (state.BlockedUntil.Value > nowUtc)
                    return TooManyAttempts(state.BlockedUntil.Value - nowUtc);
                // Block expired: a new streak starts.
                _attemptsCache.Remove(key);
            }
        }

        if (SecretCodeMatches(answer, entry.EntryValue))
        {
            lock (ATTEMPTS_LOCK)
                _attemptsCache.Remove(key);
            return null;
        }

        lock (ATTEMPTS_LOCK)
        {
            var state = _attemptsCache.TryGetValue(key, out SecretCodeAttempts current) ? current : new SecretCodeAttempts();
            state.Failures++;
            if (state.Failures >= SECRET_CODE_MAX_FAILURES)
                state.BlockedUntil = nowUtc.Add(SECRET_CODE_BLOCK_DURATION);

            _attemptsCache.Set(key, state, new MemoryCacheEntryOptions
            {
                // Housekeeping only (system clock); the block itself is decided by BlockedUntil.
                AbsoluteExpirationRelativeToNow = SECRET_CODE_BLOCK_DURATION + TimeSpan.FromMinutes(1)
            });

            if (state.BlockedUntil.HasValue)
                return TooManyAttempts(SECRET_CODE_BLOCK_DURATION);
        }

        return EntryCompletionResult.Refuse(EntryCompletionCodes.WRONG_CODE, MSG_WRONG_CODE);
    }

    private static EntryCompletionResult TooManyAttempts(TimeSpan remaining) =>
        EntryCompletionResult.Refuse(EntryCompletionCodes.TOO_MANY_ATTEMPTS, MSG_TOO_MANY_ATTEMPTS,
            retryAfterSeconds: Math.Max(1, (int)Math.Ceiling(remaining.TotalSeconds)));

    public static string AttemptsKey(long clientId, long entryId) => $"entry-secret-code:{clientId}:{entryId}";

    /// <summary>
    /// Trimmed, case-insensitive comparison in constant time: both values are upper-cased
    /// (invariant), hashed with SHA-256 (fixed length, so the length does not leak either) and
    /// compared with <see cref="CryptographicOperations.FixedTimeEquals"/>. A blank code never matches.
    /// </summary>
    public static bool SecretCodeMatches(string answer, string secretCode)
    {
        if (string.IsNullOrWhiteSpace(answer) || string.IsNullOrWhiteSpace(secretCode))
            return false;

        var expected = SHA256.HashData(Encoding.UTF8.GetBytes(secretCode.Trim().ToUpperInvariant()));
        var actual = SHA256.HashData(Encoding.UTF8.GetBytes(answer.Trim().ToUpperInvariant()));
        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }

    private sealed class SecretCodeAttempts
    {
        public int Failures { get; set; }
        public DateTimeOffset? BlockedUntil { get; set; }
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
