using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.DTO.Campaign;
using Viralt.DTO.Email;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

/// <inheritdoc cref="IEmailInviteService"/>
public class EmailInviteService : IEmailInviteService
{
    public const int EMAIL_MAX_LENGTH = 180;

    public const string MSG_INVALID_EMAILS = "Dados inválidos";
    public const string EMAILS_COUNT = "emails: informe de 1 a 5 e-mails";
    public const string MSG_NO_INVITE_SENT = "No invite was sent";

    private readonly IEntryCompletionService _entryCompletionService;
    private readonly IEmailInviteRepository<EmailInvite> _inviteRepository;
    private readonly IClientRepository<Client> _clientRepository;
    private readonly IEmailNotificationService _notificationService;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<EmailInviteService> _logger;

    public EmailInviteService(
        IEntryCompletionService entryCompletionService,
        IEmailInviteRepository<EmailInvite> inviteRepository,
        IClientRepository<Client> clientRepository,
        IEmailNotificationService notificationService,
        TimeProvider timeProvider = null,
        ILogger<EmailInviteService> logger = null)
    {
        _entryCompletionService = entryCompletionService;
        _inviteRepository = inviteRepository;
        _clientRepository = clientRepository;
        _notificationService = notificationService;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _logger = logger ?? NullLogger<EmailInviteService>.Instance;
    }

    public async Task<InviteFriendsResult> InviteAsync(InviteFriendsRequest request)
    {
        if (request == null)
            return InviteFriendsResult.FromRefusal(EntryCompletionService.InvalidRequest());

        // Rules 1–7 of complete-entry (4b included): participant, entry, campaign open, confirmed e-mail…
        var check = _entryCompletionService.CheckRules(request.Token, request.EntryId);
        if (!check.Passed)
            return InviteFriendsResult.FromRefusal(check.Refusal);
        if (check.Entry.EntryType != (int)EntryActionType.EmailInvite)
            return InviteFriendsResult.FromRefusal(EntryCompletionResult.Refuse(
                EntryCompletionCodes.ENTRY_TYPE_UNAVAILABLE, EntryCompletionService.MSG_ENTRY_TYPE_UNAVAILABLE));

        var emails = request.Emails ?? new List<string>();
        if (emails.Count < 1 || emails.Count > IEmailInviteService.MAX_EMAILS_PER_REQUEST)
            throw new DomainValidationException(MSG_INVALID_EMAILS, new[] { EMAILS_COUNT });

        var client = check.Client;
        var campaign = check.Campaign;
        var entry = check.Entry;
        var points = entry.Entries;
        var ownEmail = Client.NormalizeEmail(client.Email);
        // 20 invites per participant per campaign, or fewer when the organizer set "invites that score".
        var limit = Math.Min(IEmailInviteService.MAX_INVITES_PER_PARTICIPANT,
            entry.ReferralLimit ?? IEmailInviteService.MAX_INVITES_PER_PARTICIPANT);
        var used = _inviteRepository.CountByClient(client.ClientId);

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var results = new List<InviteEmailResult>();
        var earned = 0;

        foreach (var raw in emails)
        {
            var display = raw?.Trim() ?? string.Empty;
            var email = Client.NormalizeEmail(raw);
            string status;

            if (email.Length == 0 || email.Length > EMAIL_MAX_LENGTH || !EmailValidator.IsValidEmail(email))
                status = EmailInviteStatus.INVALID_EMAIL;
            else if (ownEmail.Length > 0 && email == ownEmail)
                status = EmailInviteStatus.SELF;
            else if (!seen.Add(email))
                status = EmailInviteStatus.DUPLICATE;
            else if (_inviteRepository.ExistsByCampaignAndEmail(campaign.CampaignId, email))
                status = EmailInviteStatus.ALREADY_INVITED;
            else if (_clientRepository.GetByEmail(campaign.CampaignId, email) != null)
                status = EmailInviteStatus.ALREADY_REGISTERED;
            else if (used >= limit)
                status = EmailInviteStatus.LIMIT_REACHED;
            else
                status = await SendOneAsync(client, campaign, entry, email, points);

            if (status == EmailInviteStatus.SENT)
            {
                used++;
                earned += points;
            }
            results.Add(new InviteEmailResult { Email = display, Status = status });
        }

        var total = _clientRepository.GetById(client.ClientId)?.TotalEntries ?? client.TotalEntries;
        if (results.All(r => r.Status != EmailInviteStatus.SENT))
        {
            return new InviteFriendsResult
            {
                Sucesso = false,
                Code = EntryCompletionCodes.NO_INVITE_SENT,
                Mensagem = MSG_NO_INVITE_SENT,
                Results = results,
                EntriesEarned = 0,
                TotalEntries = total
            };
        }

        return new InviteFriendsResult
        {
            Sucesso = true,
            Results = results,
            EntriesEarned = earned,
            TotalEntries = total
        };
    }

    public void MarkRegistered(long campaignId, string email, long registeredClientId)
    {
        var normalized = Client.NormalizeEmail(email);
        if (normalized.Length == 0)
            return;
        _inviteRepository.MarkRegistered(campaignId, normalized, registeredClientId);
    }

    /// <summary>Invite + points in one SaveChanges, then the e-mail; a send failure undoes both.</summary>
    private async Task<string> SendOneAsync(Client client, Campaign campaign, CampaignEntry entry, string email, int points)
    {
        var invite = new EmailInvite
        {
            CampaignId = campaign.CampaignId,
            ClientId = client.ClientId,
            EntryId = entry.EntryId,
            Email = email,
            CreatedAt = DbClock.UtcNow(_timeProvider)
        };

        var clientEntryId = _inviteRepository.InsertAndCredit(invite, points);
        if (!clientEntryId.HasValue)
            return EmailInviteStatus.ALREADY_INVITED; // invited meanwhile by someone else

        if (await _notificationService.SendFriendInviteAsync(client, campaign, email))
            return EmailInviteStatus.SENT;

        try
        {
            _inviteRepository.RemoveAndDebit(invite, clientEntryId.Value, points);
        }
        catch (Exception ex)
        {
            // Never the friend's e-mail in the log: the invite id is enough to find the row.
            _logger.LogError(ex, "Falha ao desfazer o convite {InviteId} do participante {ClientId} após erro de envio",
                invite.InviteId, client.ClientId);
            throw;
        }
        return EmailInviteStatus.SEND_FAILED;
    }
}
