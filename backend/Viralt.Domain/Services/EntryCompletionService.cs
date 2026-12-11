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
/// answer check (feature 008: secret code, bonus question, crypto wallet; feature 009: refer a
/// friend, newsletter, upload/purchase, survey, loyalty bonus). Link actions, custom action and
/// add-to-calendar are completed on the honor system and ignore <c>entryValue</c>. The completion
/// row and the participant's new total are written in a single <c>SaveChanges</c>.
/// <para>
/// Moderation (feature 009, research R2): an approved row (status 1, every legacy row) counts as
/// completed; a pending row (2) blocks a new submission of the same entry
/// (<see cref="EntryCompletionCodes.SUBMISSION_PENDING"/>) and counts for "mandatory first"; a
/// rejected row (3) is ignored.
/// </para>
/// <para>
/// Feature 010: rule 4b (right after "campaign open") refuses every entry but confirm-e-mail (50)
/// with <see cref="EntryCompletionCodes.EMAIL_NOT_CONFIRMED"/> while the participant of a campaign
/// that requires e-mail verification has not confirmed it. Confirm-e-mail (50) is credited only to a
/// confirmed participant; invite by e-mail (51) only through <c>invite-friends</c>
/// (<see cref="EntryCompletionCodes.USE_INVITE_FORM"/>), one row per invite sent.
/// </para>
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
    public const string MSG_FILE_REQUIRED = "A file is required (use submit-entry)";
    public const string MSG_INVALID_FILE_TYPE = "Unsupported file type (use JPG, PNG, WEBP, GIF or PDF)";
    public const string MSG_FILE_TOO_LARGE = "The file must have at most 10 MB";
    public const string MSG_SUBMISSION_PENDING = "A submission of this entry is already under review";
    public const string MSG_REFERRAL_AUTOMATIC = "Referral points are credited automatically when a friend signs up";
    public const string MSG_INVALID_SURVEY = "Invalid survey answers";
    public const string MSG_CONSENT_REQUIRED = "Consent is required";
    public const string MSG_EMAIL_REQUIRED = "An e-mail is required for this entry";
    /// <summary>Fixed message: never reveals which or how many campaigns were found (FR-011).</summary>
    public const string MSG_LOYALTY_NOT_ELIGIBLE = "This bonus is for participants who joined previous campaigns";
    public const string MSG_EMAIL_NOT_CONFIRMED = "Confirm your e-mail to earn points";
    public const string MSG_USE_INVITE_FORM = "Invite your friends with the invite form";

    /// <summary>Wrong secret codes in a row, per (participant, entry), that trigger the block.</summary>
    public const int SECRET_CODE_MAX_FAILURES = 5;
    /// <summary>Block after <see cref="SECRET_CODE_MAX_FAILURES"/>; also how long a failure streak is remembered.</summary>
    public static readonly TimeSpan SECRET_CODE_BLOCK_DURATION = TimeSpan.FromMinutes(10);
    public const int ANSWER_MAX_LENGTH = 300;
    public const int WALLET_MIN_LENGTH = 26;
    public const int WALLET_MAX_LENGTH = 128;
    public const int SURVEY_ANSWER_MAX_LENGTH = 300;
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

    public EntryCompletionResult Complete(string token, long entryId, string entryValue) =>
        CompleteWithInput(token, entryId, new EntryCompletionInput { EntryValue = entryValue });

    public EntryCompletionResult CompleteWithInput(string token, long entryId, EntryCompletionInput input)
    {
        input ??= new EntryCompletionInput();

        var check = CheckRules(token, entryId);
        if (!check.Passed)
            return check.Refusal;

        var client = check.Client;
        var entry = check.Entry;
        var now = check.Now;

        // 8. Per-type answer check, right before writing (contracts/api.md).
        var refusal = CheckAnswer(client, check.Campaign, entry, input, out var storedValue, out var answerData);
        if (refusal != null)
            return refusal;

        var points = entry.Entries;
        // Computed before the insert: the repository may credit the very same tracked instance.
        var newTotal = client.TotalEntries + points;
        var completion = new ClientEntry
        {
            ClientId = client.ClientId,
            EntryId = entry.EntryId,
            Status = ClientEntryStatus.APPROVED,
            // Answer types (7, 8, 22) keep the participant's value, trimmed; the newsletter (4)
            // keeps the consent text accepted; every other type stores nothing.
            EntryValue = storedValue,
            // Survey (46): snapshot of the answers with the question texts of the time.
            AnswerData = answerData,
            CompletedAt = now,
            EntriesEarned = points,
            Verified = false
        };

        // Completion row + clients.total_entries in one SaveChanges.
        _clientEntryRepository.InsertAndCredit(completion, points);

        return EntryCompletionResult.Success(points, newTotal, now);
    }

    public EntryCompletionCheck CheckRules(string token, long entryId)
    {
        // 1. Participant, by the secret token only. A blank token would match rows without token.
        var client = string.IsNullOrWhiteSpace(token) ? null : _clientRepository.GetByToken(token);
        if (client == null)
            return Refused(EntryCompletionCodes.CLIENT_NOT_FOUND, MSG_CLIENT_NOT_FOUND);

        // 2. Entry of the participant's campaign (an entry of another campaign looks missing).
        var entry = _entryRepository.GetById(entryId);
        if (entry == null || entry.CampaignId != client.CampaignId)
            return Refused(EntryCompletionCodes.ENTRY_NOT_FOUND, MSG_ENTRY_NOT_FOUND);

        // 3. Campaign published, not ended/paused/archived and inside its period.
        var now = DbClock.UtcNow(_timeProvider);
        var campaign = _campaignRepository.GetById(client.CampaignId);
        if (!IsOpen(campaign, now))
            return Refused(EntryCompletionCodes.CAMPAIGN_CLOSED, MSG_CAMPAIGN_CLOSED);

        // 4b. Campaign that requires a confirmed e-mail (feature 010, research R7): nothing but the
        //     confirm-e-mail entry (50), which has its own rule, until the participant confirms.
        if (campaign.RequireEmailVerification && !client.EmailVerified
            && entry.EntryType != (int)EntryActionType.ConfirmEmail)
            return Refused(EntryCompletionCodes.EMAIL_NOT_CONFIRMED, MSG_EMAIL_NOT_CONFIRMED);

        // 4. Only enabled action types can be completed (a link action without its link, e.g. a
        //    legacy seed entry, is not offered by the public page and cannot be completed either).
        if (!IsCompletable(entry))
            return Refused(EntryCompletionCodes.ENTRY_TYPE_UNAVAILABLE, MSG_ENTRY_TYPE_UNAVAILABLE);

        var completions = _clientEntryRepository.ListByClient(client.ClientId).ToList();

        // 5. While a mandatory entry is pending, only mandatory entries are available. Mandatory
        //    entries of a disabled type cannot be completed, so they do not block the others.
        if (!entry.Mandatory && HasPendingMandatory(campaign.CampaignId, completions, client))
            return Refused(EntryCompletionCodes.MANDATORY_PENDING, MSG_MANDATORY_PENDING);

        // 6. Unlock by points already earned.
        if (client.TotalEntries < entry.UnlockAfterPoints)
            return EntryCompletionCheck.Refused(EntryCompletionResult.Refuse(EntryCompletionCodes.LOCKED, MSG_LOCKED,
                entry.UnlockAfterPoints - client.TotalEntries));

        // 7. Once, or once per calendar day in the campaign time zone (research R2): rejected rows
        //    are ignored, a pending row blocks a new submission. Refer-a-friend rows are one per
        //    credited referral and invite-by-e-mail rows one per invite sent (feature 010), not
        //    completions by the participant, so they never count here.
        if (!HasRowPerEvent(entry.EntryType))
        {
            var previous = completions
                .Where(c => c.EntryId == entry.EntryId && !IsRejected(c))
                .ToList();
            if (previous.Any(IsPending))
                return Refused(EntryCompletionCodes.SUBMISSION_PENDING, MSG_SUBMISSION_PENDING);

            if (previous.Count > 0)
            {
                if (!entry.Daily || EntryActionTypes.IsOnceOnly(entry.EntryType))
                    return Refused(EntryCompletionCodes.ALREADY_COMPLETED, MSG_ALREADY_COMPLETED);

                var timeZone = ResolveTimeZone(campaign.Timezone);
                var today = LocalDate(now, timeZone);
                if (previous.Any(c => LocalDate(c.CompletedAt, timeZone) == today))
                    return Refused(EntryCompletionCodes.ALREADY_COMPLETED_TODAY, MSG_ALREADY_COMPLETED_TODAY);
            }
        }

        return EntryCompletionCheck.Accepted(client, entry, campaign, now);
    }

    public int CreditReferral(long referrerClientId, long campaignId, long referralId)
    {
        var referrer = _clientRepository.GetById(referrerClientId);
        if (referrer == null || referrer.CampaignId != campaignId)
            return 0;

        var now = DbClock.UtcNow(_timeProvider);
        var campaign = _campaignRepository.GetById(campaignId);
        if (!IsOpen(campaign, now))
            return 0;

        // Rule 4b (feature 010, SC-004): in a campaign that requires a confirmed e-mail, a referrer
        // who has not confirmed earns nothing (the referral stays recorded without entry_id; no
        // retroactive credit, like any entry blocked for the referrer).
        if (campaign.RequireEmailVerification && !referrer.EmailVerified)
            return 0;

        // The campaign's refer-a-friend entry (the builder allows only one).
        var entry = _entryRepository.ListEntries(campaignId)
            .Where(e => e.EntryType == (int)EntryActionType.ReferAFriend && IsCompletable(e))
            .OrderBy(e => e.SortOrder)
            .ThenBy(e => e.EntryId)
            .FirstOrDefault();
        if (entry == null)
            return 0;

        var completions = _clientEntryRepository.ListByClient(referrer.ClientId).ToList();

        // The entry must be available to the referrer now (no retroactive credit later).
        if (!entry.Mandatory && HasPendingMandatory(campaignId, completions, referrer))
            return 0;
        if (referrer.TotalEntries < entry.UnlockAfterPoints)
            return 0;

        // Limit of referrals that earn points (null = no limit).
        var credited = completions.Count(c => c.EntryId == entry.EntryId && !IsRejected(c));
        if (entry.ReferralLimit.HasValue && credited >= entry.ReferralLimit.Value)
            return 0;

        var points = entry.Entries;
        var completion = new ClientEntry
        {
            ClientId = referrer.ClientId,
            EntryId = entry.EntryId,
            Status = ClientEntryStatus.APPROVED,
            CompletedAt = now,
            EntriesEarned = points,
            Verified = false
        };

        // Completion row + referrer's total + referrals.entry_id/bonus_entries_awarded in one SaveChanges.
        _clientEntryRepository.InsertAndCreditReferral(completion, points, referralId);
        return points;
    }

    /// <summary>Refer a friend (3) and invite by e-mail (51): one completion row per referral/invite.</summary>
    public static bool HasRowPerEvent(int entryType) =>
        entryType == (int)EntryActionType.ReferAFriend || entryType == (int)EntryActionType.EmailInvite;

    private static EntryCompletionCheck Refused(string code, string message) =>
        EntryCompletionCheck.Refused(EntryCompletionResult.Refuse(code, message));

    public static bool IsPending(ClientEntry completion) => completion.Status == ClientEntryStatus.PENDING;

    public static bool IsRejected(ClientEntry completion) => completion.Status == ClientEntryStatus.REJECTED;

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

    /// <summary>
    /// Enabled type and, for link actions and the Instagram actions with a target (2, 52–56,
    /// feature 011), a configured target: its own <c>targetUrl</c> or the brand profile
    /// (<c>use_brand_profile</c>, feature 014 — the profile is resolved on read and cannot be removed from
    /// the brand while an entry uses it). Publish post (57) has an optional one.
    /// </summary>
    public static bool IsCompletable(CampaignEntry entry) =>
        entry != null
        && EntryActionTypes.IsEnabled(entry.EntryType)
        && (!NeedsTargetUrl(entry.EntryType) || entry.UseBrandProfile || !string.IsNullOrWhiteSpace(entry.TargetUrl));

    private static bool NeedsTargetUrl(int entryType) =>
        EntryActionTypes.IsLink(entryType)
        || (EntryActionTypes.IsInstagram(entryType) && entryType != (int)EntryActionType.InstagramPublishPost);

    /// <remarks>
    /// Feature 010: a mandatory confirm-e-mail entry (50) cannot be completed by a participant without
    /// e-mail, so, like a disabled type, it does not block the others for him (with e-mail it does).
    /// </remarks>
    private bool HasPendingMandatory(long campaignId, IReadOnlyCollection<ClientEntry> completions, Client client)
    {
        // Approved and pending rows count as done (research R2); rejected rows do not.
        var hasEmail = !string.IsNullOrWhiteSpace(client?.Email);
        var done = completions
            .Where(c => c.EntryId.HasValue && !IsRejected(c))
            .Select(c => c.EntryId.Value)
            .ToHashSet();
        // A mandatory refer-a-friend entry (legacy data; the validator refuses it) cannot be
        // completed by the participant, so, like a disabled type, it does not block the others.
        return _entryRepository.ListEntries(campaignId)
            .Any(e => e.Mandatory
                      && IsCompletable(e)
                      && e.EntryType != (int)EntryActionType.ReferAFriend
                      && !(e.EntryType == (int)EntryActionType.ConfirmEmail && !hasEmail)
                      && !done.Contains(e.EntryId));
    }

    /// <summary>
    /// Validates the participant's input for the types that need one and returns what to store:
    /// <paramref name="storedValue"/> (<c>entry_value</c>: trimmed answer of 7/8/22, consent text of
    /// 4) and <paramref name="answerData"/> (<c>answer_data</c>: survey snapshot of 46). Null when accepted.
    /// </summary>
    private EntryCompletionResult CheckAnswer(Client client, Campaign campaign, CampaignEntry entry,
        EntryCompletionInput input, out string storedValue, out string answerData)
    {
        storedValue = null;
        answerData = null;
        var answer = input.EntryValue?.Trim() ?? string.Empty;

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

            case EntryActionType.ReferAFriend:
                // Credited automatically on the friend's registration (research R6).
                return EntryCompletionResult.Refuse(EntryCompletionCodes.REFERRAL_AUTOMATIC, MSG_REFERRAL_AUTOMATIC);

            case EntryActionType.UploadFile:
            case EntryActionType.ManualPurchase:
                // Moderated: only through submit-entry (research R5).
                return EntryCompletionResult.Refuse(EntryCompletionCodes.FILE_REQUIRED, MSG_FILE_REQUIRED);

            case EntryActionType.NewsletterSubscription:
                if (string.IsNullOrWhiteSpace(client.Email))
                    return EntryCompletionResult.Refuse(EntryCompletionCodes.EMAIL_REQUIRED, MSG_EMAIL_REQUIRED);
                if (input.Consent != true)
                    return EntryCompletionResult.Refuse(EntryCompletionCodes.CONSENT_REQUIRED, MSG_CONSENT_REQUIRED);
                // The consent text the participant accepted, as shown now (research R9).
                storedValue = entry.EntryLabel;
                return null;

            case EntryActionType.Survey:
                return CheckSurvey(entry, input.SurveyAnswers, out answerData);

            case EntryActionType.ConfirmEmail:
                // Credited once the e-mail is confirmed (also when the entry was added afterwards).
                if (string.IsNullOrWhiteSpace(client.Email))
                    return EntryCompletionResult.Refuse(EntryCompletionCodes.EMAIL_REQUIRED, MSG_EMAIL_REQUIRED);
                if (!client.EmailVerified)
                    return EntryCompletionResult.Refuse(EntryCompletionCodes.EMAIL_NOT_CONFIRMED, MSG_EMAIL_NOT_CONFIRMED);
                return null;

            case EntryActionType.EmailInvite:
                // Points per invite sent, only through invite-friends (research R9).
                return EntryCompletionResult.Refuse(EntryCompletionCodes.USE_INVITE_FORM, MSG_USE_INVITE_FORM);

            case EntryActionType.LoyaltyBonus:
                if (string.IsNullOrWhiteSpace(client.Email))
                    return EntryCompletionResult.Refuse(EntryCompletionCodes.EMAIL_REQUIRED, MSG_EMAIL_REQUIRED);
                var minimum = Math.Max(1, entry.MinPreviousCampaigns ?? 1);
                var previousCampaigns = _clientRepository.CountOtherCampaignsByEmail(campaign.UserId, client.Email, campaign.CampaignId);
                if (previousCampaigns < minimum)
                    return EntryCompletionResult.Refuse(EntryCompletionCodes.LOYALTY_NOT_ELIGIBLE, MSG_LOYALTY_NOT_ELIGIBLE);
                return null;

            default:
                // Honor system (link, Instagram actions, custom action, add to calendar): entryValue is ignored.
                return null;
        }

        storedValue = answer;
        return null;
    }

    /// <summary>
    /// Survey answers (research R8): required questions answered, text 1–300 characters (trimmed),
    /// options that exist, one option for <c>single</c>, unknown or repeated questions refused.
    /// On success <paramref name="answerData"/> is the snapshot with the question and option texts
    /// of the time; on failure <c>erros</c> has one message per question (<c>"{questionId}: …"</c>).
    /// </summary>
    private static EntryCompletionResult CheckSurvey(CampaignEntry entry, IReadOnlyList<EntrySurveyAnswerInput> answers,
        out string answerData)
    {
        answerData = null;
        var questions = (EntryJson.ParseSurvey(entry.SurveyData)?.Questions ?? new List<EntrySurveyQuestionInfo>())
            .Where(q => q != null && !string.IsNullOrWhiteSpace(q.Id))
            .GroupBy(q => q.Id)
            .Select(g => g.First())
            .ToList();
        if (questions.Count == 0)
            return InvalidSurvey(new[] { "survey: a pesquisa não tem perguntas" });

        var known = questions.Select(q => q.Id).ToHashSet();
        var errors = new List<string>();
        var given = new Dictionary<string, EntrySurveyAnswerInput>();
        foreach (var item in answers ?? Array.Empty<EntrySurveyAnswerInput>())
        {
            if (item == null)
                continue;
            var questionId = item.QuestionId?.Trim() ?? string.Empty;
            if (!known.Contains(questionId))
                errors.Add($"{questionId}: pergunta desconhecida");
            else if (!given.TryAdd(questionId, item))
                errors.Add($"{questionId}: pergunta respondida mais de uma vez");
        }

        var snapshot = new List<EntrySurveyAnswerSnapshot>();
        foreach (var question in questions)
        {
            given.TryGetValue(question.Id, out var item);

            if (!EntrySurveyQuestionKinds.IsChoice(question.Kind))
            {
                var text = item?.Text?.Trim() ?? string.Empty;
                if (text.Length == 0)
                {
                    if (question.Required)
                        errors.Add($"{question.Id}: responda esta pergunta");
                    continue;
                }
                if (text.Length > SURVEY_ANSWER_MAX_LENGTH)
                {
                    errors.Add($"{question.Id}: a resposta deve ter no máximo 300 caracteres");
                    continue;
                }
                snapshot.Add(new EntrySurveyAnswerSnapshot { QuestionId = question.Id, Question = question.Text, Answer = text });
                continue;
            }

            var chosen = (item?.OptionIds ?? new List<string>())
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Select(id => id.Trim())
                .Distinct()
                .ToList();
            if (chosen.Count == 0)
            {
                if (question.Required)
                    errors.Add($"{question.Id}: responda esta pergunta");
                continue;
            }

            var options = (question.Options ?? new List<EntrySurveyOptionInfo>()).Where(o => o != null).ToList();
            if (chosen.Any(id => options.All(o => o.Id != id)))
            {
                errors.Add($"{question.Id}: opção inválida");
                continue;
            }
            if (question.Kind == EntrySurveyQuestionKinds.SINGLE && chosen.Count > 1)
            {
                errors.Add($"{question.Id}: escolha apenas uma opção");
                continue;
            }

            snapshot.Add(new EntrySurveyAnswerSnapshot
            {
                QuestionId = question.Id,
                Question = question.Text,
                // Option texts of the time, in the order of the survey.
                Answer = options.Where(o => chosen.Contains(o.Id)).Select(o => o.Text).ToList()
            });
        }

        if (errors.Count > 0)
            return InvalidSurvey(errors);

        answerData = EntryJson.SerializeAnswers(snapshot);
        return null;
    }

    private static EntryCompletionResult InvalidSurvey(IReadOnlyList<string> errors) =>
        EntryCompletionResult.Refuse(EntryCompletionCodes.INVALID_SURVEY, MSG_INVALID_SURVEY, erros: errors);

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
