using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.DTO.Campaign;
using Viralt.DTO.Email;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

/// <inheritdoc cref="IEmailConfirmationService"/>
public class EmailConfirmationService : IEmailConfirmationService
{
    public const int CODE_BYTES = 32;

    public const string MSG_CLIENT_NOT_FOUND = "Client not found";
    public const string MSG_EMAIL_REQUIRED = "An e-mail is required to confirm";
    public const string MSG_EMAIL_ALREADY_CONFIRMED = "E-mail already confirmed";
    public const string MSG_RATE_LIMITED = "Wait before asking for a new link";
    public const string MSG_SEND_FAILED = "The e-mail could not be sent now. Try again in a few minutes";
    public const string MSG_LINK_SENT = "Confirmation link sent";
    public const string MSG_INVALID_LINK = "Invalid confirmation link";
    public const string MSG_LINK_EXPIRED = "Confirmation link expired";
    public const string MSG_LINK_USED = "Confirmation link already used";
    public const string MSG_CONFIRMED = "E-mail confirmed";

    private readonly IEmailConfirmationTokenRepository<EmailConfirmationToken> _tokenRepository;
    private readonly IClientRepository<Client> _clientRepository;
    private readonly ICampaignRepository<Campaign> _campaignRepository;
    private readonly ICampaignEntryRepository<CampaignEntry> _entryRepository;
    private readonly IReferralRepository<Referral> _referralRepository;
    private readonly IEntryCompletionService _entryCompletionService;
    private readonly IEmailNotificationService _notificationService;
    private readonly IMemoryCache _memoryCache;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<EmailConfirmationService> _logger;

    public EmailConfirmationService(
        IEmailConfirmationTokenRepository<EmailConfirmationToken> tokenRepository,
        IClientRepository<Client> clientRepository,
        ICampaignRepository<Campaign> campaignRepository,
        ICampaignEntryRepository<CampaignEntry> entryRepository,
        IReferralRepository<Referral> referralRepository,
        IEntryCompletionService entryCompletionService,
        IEmailNotificationService notificationService,
        IMemoryCache memoryCache = null,
        TimeProvider timeProvider = null,
        ILogger<EmailConfirmationService> logger = null)
    {
        _tokenRepository = tokenRepository;
        _clientRepository = clientRepository;
        _campaignRepository = campaignRepository;
        _entryRepository = entryRepository;
        _referralRepository = referralRepository;
        _entryCompletionService = entryCompletionService;
        _notificationService = notificationService;
        _memoryCache = memoryCache ?? new MemoryCache(new MemoryCacheOptions());
        _timeProvider = timeProvider ?? TimeProvider.System;
        _logger = logger ?? NullLogger<EmailConfirmationService>.Instance;
    }

    // ---------- tokens ----------

    public async Task<string> CreateTokenAsync(EmailConfirmationPurpose purpose, long ownerId, string email)
    {
        var now = Now();
        var active = purpose == EmailConfirmationPurpose.Account
            ? await _tokenRepository.ListActiveByUserAsync(ownerId, now)
            : await _tokenRepository.ListActiveByClientAsync(ownerId, now);
        foreach (var previous in active)
        {
            previous.MarkUsed(now);
            await _tokenRepository.UpdateAsync(previous);
        }

        var code = GenerateCode();
        await _tokenRepository.InsertAsync(new EmailConfirmationToken
        {
            Purpose = (int)purpose,
            UserId = purpose == EmailConfirmationPurpose.Account ? ownerId : null,
            ClientId = purpose == EmailConfirmationPurpose.Participant ? ownerId : null,
            Email = Client.NormalizeEmail(email),
            TokenHash = HashCode(code),
            CreatedAt = now,
            ExpiresAt = now.Add(EmailConfirmationToken.VALIDITY)
        });
        return code;
    }

    public async Task<EmailConfirmationLookup> ConsumeAsync(EmailConfirmationPurpose purpose, string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return new EmailConfirmationLookup { Status = EmailConfirmationStatus.Invalid };

        var token = await _tokenRepository.GetByTokenHashAsync(HashCode(code.Trim()));
        if (token == null || token.Purpose != (int)purpose)
            return new EmailConfirmationLookup { Status = EmailConfirmationStatus.Invalid };

        var now = Now();
        if (token.IsUsed)
            return new EmailConfirmationLookup { Status = EmailConfirmationStatus.Used, Token = token };
        if (token.IsExpired(now))
            return new EmailConfirmationLookup { Status = EmailConfirmationStatus.Expired, Token = token };

        token.MarkUsed(now);
        await _tokenRepository.UpdateAsync(token);
        return new EmailConfirmationLookup { Status = EmailConfirmationStatus.Valid, Token = token };
    }

    /// <summary>SHA-256 (lower-case hex, 64 chars) of the code sent by e-mail; only this is stored.</summary>
    public static string HashCode(string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code))).ToLowerInvariant();

    /// <summary>32 random bytes, Base64Url without padding.</summary>
    public static string GenerateCode() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(CODE_BYTES)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    // ---------- participant ----------

    public async Task<EmailSendResult> SendParticipantConfirmationAsync(string token)
    {
        var client = string.IsNullOrWhiteSpace(token) ? null : _clientRepository.GetByToken(token);
        if (client == null)
            return EmailSendResult.Fail(EntryCompletionCodes.CLIENT_NOT_FOUND, MSG_CLIENT_NOT_FOUND);
        if (string.IsNullOrWhiteSpace(client.Email))
            return EmailSendResult.Fail(EntryCompletionCodes.EMAIL_REQUIRED, MSG_EMAIL_REQUIRED);
        if (client.EmailVerified)
            return EmailSendResult.Fail(EntryCompletionCodes.EMAIL_ALREADY_CONFIRMED, MSG_EMAIL_ALREADY_CONFIRMED);

        var campaign = _campaignRepository.GetById(client.CampaignId);
        if (campaign == null)
            return EmailSendResult.Fail(EntryCompletionCodes.CLIENT_NOT_FOUND, MSG_CLIENT_NOT_FOUND);

        if (!EmailSendLimiter.TryAcquire(_memoryCache, EmailSendLimiter.ParticipantKey(client.ClientId),
                EmailSendLimiter.PARTICIPANT_LIMITS, _timeProvider.GetUtcNow(), out var retryAfter))
            return EmailSendResult.Fail(EntryCompletionCodes.CONFIRMATION_RATE_LIMITED, MSG_RATE_LIMITED, retryAfter);

        var code = await CreateTokenAsync(EmailConfirmationPurpose.Participant, client.ClientId, client.Email);
        return await _notificationService.SendParticipantConfirmationAsync(client, campaign, code)
            ? EmailSendResult.Sent(MSG_LINK_SENT)
            : EmailSendResult.Fail(EntryCompletionCodes.SEND_FAILED, MSG_SEND_FAILED);
    }

    public async Task<ConfirmEmailResult> ConfirmParticipantEmailAsync(string code)
    {
        var lookup = await ConsumeAsync(EmailConfirmationPurpose.Participant, code);
        var client = lookup.Token?.ClientId is long clientId ? _clientRepository.GetById(clientId) : null;
        var campaign = client == null ? null : _campaignRepository.GetById(client.CampaignId);
        if (client == null || campaign == null)
            return ConfirmEmailResult.Fail(EntryCompletionCodes.INVALID_CONFIRMATION_LINK, MSG_INVALID_LINK);

        switch (lookup.Status)
        {
            case EmailConfirmationStatus.Used:
                return ConfirmEmailResult.Fail(EntryCompletionCodes.CONFIRMATION_LINK_USED, MSG_LINK_USED, campaign.Slug);
            case EmailConfirmationStatus.Expired:
                return ConfirmEmailResult.Fail(EntryCompletionCodes.CONFIRMATION_LINK_EXPIRED, MSG_LINK_EXPIRED, campaign.Slug);
            case EmailConfirmationStatus.Invalid:
                return ConfirmEmailResult.Fail(EntryCompletionCodes.INVALID_CONFIRMATION_LINK, MSG_INVALID_LINK, campaign.Slug);
        }

        // The link confirms only the e-mail it was sent to.
        if (Client.NormalizeEmail(client.Email) != lookup.Token.Email)
            return ConfirmEmailResult.Fail(EntryCompletionCodes.INVALID_CONFIRMATION_LINK, MSG_INVALID_LINK, campaign.Slug);

        // Valid for the whole campaign (FR-009), even if the campaign is closed (no points then).
        var newlyVerified = !client.EmailVerified;
        if (newlyVerified)
        {
            client.EmailVerified = true;
            client.EmailVerifiedAt = Now();
            client = _clientRepository.Update(client);
        }

        // 1. Confirm-e-mail entry (50), through every completion rule (open, mandatory first, unlock, once).
        var earned = 0;
        var total = client.TotalEntries;
        var confirmEntry = _entryRepository.ListEntries(campaign.CampaignId)
            .Where(e => e.EntryType == (int)EntryActionType.ConfirmEmail && EntryCompletionService.IsCompletable(e))
            .OrderBy(e => e.SortOrder)
            .ThenBy(e => e.EntryId)
            .FirstOrDefault();
        if (confirmEntry != null)
        {
            var completion = _entryCompletionService.Complete(client.Token, confirmEntry.EntryId, null);
            if (completion.Sucesso)
            {
                earned = completion.EntriesEarned ?? 0;
                total = completion.TotalEntries ?? total + earned;
            }
        }

        // 2. Referral deferred until the friend confirmed (research R8).
        if (newlyVerified && campaign.RequireEmailVerification)
        {
            var referral = _referralRepository.GetUncreditedByReferred(client.ClientId);
            if (referral != null)
                _entryCompletionService.CreditReferral(referral.ReferrerClientId, campaign.CampaignId, referral.ReferralId);
        }

        return new ConfirmEmailResult
        {
            Sucesso = true,
            Mensagem = MSG_CONFIRMED,
            CampaignSlug = campaign.Slug,
            EntriesEarned = earned,
            TotalEntries = total
        };
    }

    public async Task SendParticipantRegistrationEmailsAsync(long clientId)
    {
        try
        {
            var client = _clientRepository.GetById(clientId);
            if (client == null || string.IsNullOrWhiteSpace(client.Email))
                return;
            var campaign = _campaignRepository.GetById(client.CampaignId);
            if (campaign == null)
                return;

            var needsConfirmation = campaign.RequireEmailVerification && !client.EmailVerified;
            if (!campaign.WelcomeEmailEnabled && !needsConfirmation)
                return;

            string code = null;
            if (needsConfirmation)
            {
                code = await CreateTokenAsync(EmailConfirmationPurpose.Participant, client.ClientId, client.Email);
                // The automatic link counts for the "1 per minute" of send-confirmation.
                EmailSendLimiter.TryAcquire(_memoryCache, EmailSendLimiter.ParticipantKey(client.ClientId),
                    EmailSendLimiter.PARTICIPANT_LIMITS, _timeProvider.GetUtcNow(), out _);
            }

            // One e-mail only: the welcome carries the confirmation block when both apply (US6-3).
            if (campaign.WelcomeEmailEnabled)
                await _notificationService.SendParticipantWelcomeAsync(client, campaign, code);
            else
                await _notificationService.SendParticipantConfirmationAsync(client, campaign, code);
        }
        catch (Exception ex)
        {
            // The registration never fails because of the e-mail (FR-016). No code nor link here.
            _logger.LogError(ex, "Falha ao preparar os e-mails de inscrição do participante {ClientId}", clientId);
        }
    }

    private DateTime Now() => DbClock.UtcNow(_timeProvider);
}
