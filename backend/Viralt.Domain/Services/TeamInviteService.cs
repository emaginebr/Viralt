using FluentValidation;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.DTO.Settings;
using Viralt.DTO.Team;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

/// <inheritdoc cref="ITeamInviteService"/>
public class TeamInviteService : ITeamInviteService
{
    public const string MSG_INVALID_DATA = "Dados inválidos";
    public const string MSG_CANNOT_INVITE_SELF = "Você não pode convidar o seu próprio e-mail.";
    public const string MSG_ALREADY_MEMBER = "Esta pessoa já faz parte do time.";

    public const string MSG_INVITE_LIMIT = "Você atingiu o limite de {0} convites por e-mail hoje. Tente novamente amanhã.";
    public const string MSG_INVITE_NOT_FOUND = "Convite não encontrado";
    public const string MSG_INVITE_INVALID = "Convite inválido, expirado ou revogado.";
    public const string MSG_EMAIL_MISMATCH = "Este convite foi enviado para outro e-mail. Entre com a conta do e-mail convidado.";
    public const string MSG_CANNOT_JOIN_OWN_TEAM = "Você é o dono deste time.";
    public const string MSG_INVITE_SENT = "Convite enviado.";
    public const string MSG_INVITE_NOT_SENT = "Convite criado, mas o e-mail não pôde ser enviado agora. Tente reenviar em alguns minutos.";

    /// <summary>Expired invites (not revoked) stay listed in <c>GET api/Team</c> for this long.</summary>
    public static readonly TimeSpan EXPIRED_LISTING_WINDOW = TimeSpan.FromDays(30);

    private readonly ITeamInviteRepository<TeamInvite> _inviteRepository;
    private readonly ITeamMemberRepository<TeamMember> _memberRepository;
    private readonly IUserRepository<User> _userRepository;
    private readonly IEmailNotificationService _notificationService;
    private readonly IValidator<InviteEmailInput> _emailValidator;
    private readonly IValidator<InviteLinkInput> _linkValidator;
    private readonly TeamSettings _settings;
    private readonly IPlanLimitService _planLimits;
    private readonly FrontendSetting _frontendSetting;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<TeamInviteService> _logger;

    public TeamInviteService(
        ITeamInviteRepository<TeamInvite> inviteRepository,
        ITeamMemberRepository<TeamMember> memberRepository,
        IUserRepository<User> userRepository,
        IEmailNotificationService notificationService,
        IValidator<InviteEmailInput> emailValidator,
        IValidator<InviteLinkInput> linkValidator,
        IPlanLimitService planLimits,
        IOptions<TeamSettings> settings = null,
        IOptions<FrontendSetting> frontendSetting = null,
        TimeProvider timeProvider = null,
        ILogger<TeamInviteService> logger = null)
    {
        _inviteRepository = inviteRepository;
        _memberRepository = memberRepository;
        _userRepository = userRepository;
        _notificationService = notificationService;
        _emailValidator = emailValidator;
        _linkValidator = linkValidator;
        _settings = settings?.Value ?? new TeamSettings();
        _planLimits = planLimits ?? throw new ArgumentNullException(nameof(planLimits));
        _frontendSetting = frontendSetting?.Value ?? new FrontendSetting();
        _timeProvider = timeProvider ?? TimeProvider.System;
        _logger = logger ?? NullLogger<TeamInviteService>.Instance;
    }

    // ---------- owner ----------

    public async Task<InviteResult> InviteByEmailAsync(long ownerUserId, InviteEmailInput input)
    {
        // Feature 017: the free plan has no team → 403 PLAN_LIMIT_REACHED (limit: team). Paid plans: unlimited members.
        _planLimits.EnsureTeamAllowed(ownerUserId);
        Validate(_emailValidator, input ?? new InviteEmailInput());
        var email = User.NormalizeEmail(input.Email);

        var owner = await _userRepository.GetByIdAsync(ownerUserId)
            ?? throw new UnauthorizedException();
        if (User.NormalizeEmail(owner.Email) == email)
            throw new DomainValidationException(MSG_CANNOT_INVITE_SELF, new[] { MSG_CANNOT_INVITE_SELF }, TeamCodes.CANNOT_INVITE_SELF);

        var invited = await _userRepository.GetByEmailAsync(email);
        if (invited != null && _memberRepository.Exists(ownerUserId, invited.UserId))
            throw new ConflictException(MSG_ALREADY_MEMBER, TeamCodes.ALREADY_MEMBER);

        var now = Now();
        var max = _settings.EffectiveMaxEmailInvitesPerDay;
        if (_inviteRepository.CountEmailInvitesSince(ownerUserId, now.Date) >= max)
        {
            var message = string.Format(MSG_INVITE_LIMIT, max);
            throw new DomainValidationException(message, new[] { message }, TeamCodes.TEAM_INVITE_LIMIT);
        }

        // One pending invite per address: resending revokes the previous one first (partial unique index).
        var previous = _inviteRepository.GetPendingByEmail(ownerUserId, email);
        if (previous != null)
        {
            previous.Status = (int)TeamInviteStatus.Revoked;
            previous.RevokedAt = now;
            _inviteRepository.Update(previous);
        }

        var (invite, token) = TeamInvite.Create(ownerUserId, TeamInviteKind.Email, email, null,
            now.AddDays(_settings.EffectiveEmailInviteDays), now);
        invite = _inviteRepository.Insert(invite);

        // A send failure never undoes the invite (logged without address, link nor token).
        var sent = await _notificationService.SendTeamInviteAsync(owner, invite, token);
        if (!sent)
            _logger.LogWarning("Convite de time {InviteId} criado sem envio de e-mail", invite.TeamInviteId);

        return new InviteResult
        {
            Sucesso = true,
            Mensagem = sent ? MSG_INVITE_SENT : MSG_INVITE_NOT_SENT,
            Invite = MapToDto(invite, now),
            EmailSent = sent
        };
    }

    public InviteLinkResult CreateLink(long ownerUserId, InviteLinkInput input)
    {
        _planLimits.EnsureTeamAllowed(ownerUserId);
        input ??= new InviteLinkInput();
        Validate(_linkValidator, input);

        var now = Now();
        var days = input.ExpiresInDays ?? _settings.EffectiveEmailInviteDays;
        var (invite, token) = TeamInvite.Create(ownerUserId, TeamInviteKind.Link, null, input.MaxUses, now.AddDays(days), now);
        invite = _inviteRepository.Insert(invite);

        return new InviteLinkResult
        {
            Sucesso = true,
            Invite = MapToDto(invite, now),
            Url = InviteUrl(token)
        };
    }

    public void Revoke(long ownerUserId, long inviteId)
    {
        var invite = _inviteRepository.GetById(inviteId);
        if (invite == null || invite.OwnerUserId != ownerUserId)
            throw new NotFoundException(MSG_INVITE_NOT_FOUND, TeamCodes.INVITE_NOT_FOUND);

        // Idempotent; an accepted e-mail invite has nothing left to revoke (remove the member instead).
        if (invite.Status != (int)TeamInviteStatus.Pending)
            return;
        invite.Status = (int)TeamInviteStatus.Revoked;
        invite.RevokedAt = Now();
        _inviteRepository.Update(invite);
    }

    // ---------- invited person ----------

    public async Task<InvitePreviewInfo> PreviewAsync(string token)
    {
        var invite = Find(token) ?? throw new NotFoundException(MSG_INVITE_INVALID, TeamCodes.INVITE_INVALID);
        var owner = invite.Owner ?? await _userRepository.GetByIdAsync(invite.OwnerUserId);
        return new InvitePreviewInfo
        {
            Sucesso = true,
            OwnerName = OwnerName(owner),
            Kind = invite.KindName,
            EmailHint = invite.IsEmailInvite ? MaskEmail(invite.Email) : null,
            Status = invite.GetStatus(Now())
        };
    }

    public async Task<AcceptInviteResult> AcceptAsync(long userId, AcceptInviteInput input)
    {
        var now = Now();
        var invite = Find(input?.Token);
        if (invite == null || !invite.IsUsable(now))
            throw new DomainValidationException(MSG_INVITE_INVALID, new[] { MSG_INVITE_INVALID }, TeamCodes.INVITE_INVALID);

        if (invite.OwnerUserId == userId)
            throw new DomainValidationException(MSG_CANNOT_JOIN_OWN_TEAM, new[] { MSG_CANNOT_JOIN_OWN_TEAM }, TeamCodes.CANNOT_JOIN_OWN_TEAM);

        var user = await _userRepository.GetByIdAsync(userId) ?? throw new UnauthorizedException();
        if (invite.IsEmailInvite && User.NormalizeEmail(user.Email) != invite.Email)
            throw new DomainValidationException(MSG_EMAIL_MISMATCH, new[] { MSG_EMAIL_MISMATCH }, TeamCodes.INVITE_EMAIL_MISMATCH);

        return await JoinAsync(userId, invite, now);
    }

    public async Task<PendingInviteListResult> ListPendingAsync(long userId)
    {
        var user = await _userRepository.GetByIdAsync(userId) ?? throw new UnauthorizedException();
        var email = User.NormalizeEmail(user.Email);
        var result = new PendingInviteListResult { Sucesso = true };
        if (string.IsNullOrEmpty(email))
            return result;

        var memberOf = _memberRepository.ListByMember(userId).Select(m => m.OwnerUserId).ToHashSet();
        var now = Now();
        foreach (var invite in _inviteRepository.ListPendingForEmail(email, now))
        {
            if (invite.OwnerUserId == userId || memberOf.Contains(invite.OwnerUserId) || !invite.IsUsable(now))
                continue;
            var owner = invite.Owner ?? await _userRepository.GetByIdAsync(invite.OwnerUserId);
            result.Invites.Add(new PendingInviteInfo
            {
                InviteId = invite.TeamInviteId,
                OwnerUserId = invite.OwnerUserId,
                OwnerName = OwnerName(owner),
                ExpiresAt = invite.ExpiresAt,
                CreatedAt = invite.CreatedAt
            });
        }
        return result;
    }

    public async Task<AcceptInviteResult> AcceptPendingAsync(long userId, long inviteId)
    {
        var invite = _inviteRepository.GetById(inviteId);
        var user = await _userRepository.GetByIdAsync(userId) ?? throw new UnauthorizedException();
        // Only e-mail invites addressed to the user exist for this route; anything else is "not found".
        if (invite == null || !invite.IsEmailInvite || User.NormalizeEmail(user.Email) != invite.Email)
            throw new NotFoundException(MSG_INVITE_INVALID, TeamCodes.INVITE_INVALID);

        var now = Now();
        if (!invite.IsUsable(now))
            throw new DomainValidationException(MSG_INVITE_INVALID, new[] { MSG_INVITE_INVALID }, TeamCodes.INVITE_INVALID);

        if (invite.OwnerUserId == userId)
            throw new DomainValidationException(MSG_CANNOT_JOIN_OWN_TEAM, new[] { MSG_CANNOT_JOIN_OWN_TEAM }, TeamCodes.CANNOT_JOIN_OWN_TEAM);

        return await JoinAsync(userId, invite, now);
    }

    /// <summary>Shared tail of both accept routes: membership, plan of the owner, member insert and invite update.</summary>
    private async Task<AcceptInviteResult> JoinAsync(long userId, TeamInvite invite, DateTime now)
    {

        if (_memberRepository.Exists(invite.OwnerUserId, userId))
            throw new ConflictException(MSG_ALREADY_MEMBER, TeamCodes.ALREADY_MEMBER);

        // Feature 017: the owner's plan must include a team (an invite created before a downgrade stays unusable).
        _planLimits.EnsureCanJoinTeam(invite.OwnerUserId);

        _memberRepository.Insert(new TeamMember
        {
            OwnerUserId = invite.OwnerUserId,
            MemberUserId = userId,
            CreatedAt = now,
            InviteId = invite.TeamInviteId
        });

        invite.UseCount++;
        if (invite.IsEmailInvite)
        {
            invite.Status = (int)TeamInviteStatus.Accepted;
            invite.AcceptedAt = now;
        }
        _inviteRepository.Update(invite);

        var owner = invite.Owner ?? await _userRepository.GetByIdAsync(invite.OwnerUserId);
        return new AcceptInviteResult
        {
            Sucesso = true,
            OwnerUserId = invite.OwnerUserId,
            OwnerName = OwnerName(owner)
        };
    }

    // ---------- helpers ----------

    public static TeamInviteInfo MapToDto(TeamInvite model, DateTime now) => new()
    {
        InviteId = model.TeamInviteId,
        Kind = model.KindName,
        Email = model.Email,
        TokenPrefix = model.TokenPrefix,
        Status = model.GetStatus(now),
        ExpiresAt = model.ExpiresAt,
        MaxUses = model.MaxUses,
        UseCount = model.UseCount,
        CreatedAt = model.CreatedAt
    };

    /// <summary><c>ana@exemplo.com</c> → <c>a***@exemplo.com</c>.</summary>
    public static string MaskEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return null;
        var at = email.IndexOf('@');
        if (at <= 0)
            return "***";
        return $"{email[0]}***{email[at..]}";
    }

    public static string OwnerName(User owner) =>
        owner == null ? null : string.IsNullOrWhiteSpace(owner.Name) ? owner.Email : owner.Name.Trim();

    private TeamInvite Find(string token)
    {
        var value = token?.Trim();
        return TeamInvite.HasValidShape(value) ? _inviteRepository.GetByHash(TeamInvite.HashValue(value)) : null;
    }



    private string InviteUrl(string token)
    {
        var baseUrl = (_frontendSetting.BaseUrl ?? string.Empty).Trim().TrimEnd('/');
        if (string.IsNullOrEmpty(baseUrl))
            throw new InvalidOperationException("Frontend__BaseUrl não configurado: não é possível montar o link do convite.");
        return $"{baseUrl}{EmailNotificationService.TEAM_INVITE_PATH}{Uri.EscapeDataString(token)}";
    }

    private static void Validate<T>(IValidator<T> validator, T input)
    {
        var validation = validator.Validate(input);
        if (validation.IsValid)
            return;
        var first = validation.Errors[0];
        throw new DomainValidationException(first.ErrorMessage,
            validation.Errors.Select(e => e.ErrorMessage).Distinct(), first.ErrorCode);
    }

    private DateTime Now() => DbClock.UtcNow(_timeProvider);
}
