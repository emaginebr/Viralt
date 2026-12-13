using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Moq;
using Viralt.API.Controllers;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.Domain.Validators;
using Viralt.DTO.Billing;
using Viralt.DTO.MailerSend;
using Viralt.DTO.Settings;
using Viralt.Infra.AppServices;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Tests.Helpers;

/// <summary>
/// Feature 016 — teams wired as in production: real <see cref="TeamInviteService"/>, <see cref="TeamService"/>,
/// validators, <see cref="EmailNotificationService"/> and <see cref="EmailTemplateService"/>; repositories are
/// in-memory lists (Moq) and only the MailerSend provider is faked (<see cref="Sent"/>, <see cref="FailSend"/>).
/// </summary>
public sealed class TeamFixture
{
    public const string BaseUrl = "https://app.viralt.test";

    // 2026-12-11 15:00 UTC = 12:00 in Brasília.
    public static readonly DateTimeOffset Start = new(2026, 12, 11, 15, 0, 0, TimeSpan.Zero);

    private long _nextInviteId;
    private long _nextMemberId;

    public FixedTimeProvider Clock { get; } = new(Start);
    public TeamSettings Settings { get; } = new();

    /// <summary>
    /// Feature 017 — effective plan per user; users not in the map get <see cref="DefaultPlan"/>
    /// (Business: team allowed, so the feature 016 tests keep their intent).
    /// </summary>
    public Dictionary<long, PlanDefinition> Plans { get; } = new();
    public PlanDefinition DefaultPlan { get; set; } = PlanCatalog.Business;
    public PlanDefinition PlanOf(long userId) => Plans.TryGetValue(userId, out var plan) ? plan : DefaultPlan;
    public IPlanService PlanService => TestPlans.ServiceMock(PlanOf).Object;
    public IPlanLimitService PlanLimits => new PlanLimitService(PlanService,
        new Mock<ICampaignRepository<Campaign>>().Object, BrandRepository.Object, MemberRepository.Object);
    public Dictionary<long, User> Users { get; } = new();
    public List<TeamInvite> Invites { get; } = new();
    public List<TeamMember> Members { get; } = new();
    public List<BrandWritePermission> Permissions { get; } = new();
    public List<Brand> Brands { get; } = new();
    public List<MailerInfo> Sent { get; } = new();
    public bool FailSend { get; set; }
    public ListLogger<TeamInviteService> InviteLog { get; } = new();
    public ListLogger<EmailNotificationService> NotificationLog { get; } = new();

    public Mock<ITeamInviteRepository<TeamInvite>> InviteRepository { get; } = new();
    public Mock<ITeamMemberRepository<TeamMember>> MemberRepository { get; } = new();
    public Mock<IBrandWritePermissionRepository<BrandWritePermission>> PermissionRepository { get; } = new();
    public Mock<IBrandRepository<Brand>> BrandRepository { get; } = new();
    public Mock<IUserRepository<User>> UserRepository { get; } = new();
    public Mock<IImageAppService> Images { get; } = new();

    public TeamFixture()
    {
        UserRepository.Setup(r => r.GetByIdAsync(It.IsAny<long>()))
            .ReturnsAsync((long id) => Users.GetValueOrDefault(id));
        UserRepository.Setup(r => r.GetByEmailAsync(It.IsAny<string>()))
            .ReturnsAsync((string email) => Users.Values.FirstOrDefault(u => u.Email == email));

        InviteRepository.Setup(r => r.Insert(It.IsAny<TeamInvite>()))
            .Returns((TeamInvite i) => { i.TeamInviteId = ++_nextInviteId; Invites.Add(i); return i; });
        InviteRepository.Setup(r => r.Update(It.IsAny<TeamInvite>())).Returns((TeamInvite i) => i);
        InviteRepository.Setup(r => r.GetById(It.IsAny<long>()))
            .Returns((long id) => Invites.FirstOrDefault(i => i.TeamInviteId == id));
        InviteRepository.Setup(r => r.GetByHash(It.IsAny<string>()))
            .Returns((string hash) => Invites.FirstOrDefault(i => i.TokenHash == hash));
        InviteRepository.Setup(r => r.GetPendingByEmail(It.IsAny<long>(), It.IsAny<string>()))
            .Returns((long owner, string email) => Invites.FirstOrDefault(i =>
                i.OwnerUserId == owner && i.Email == email && i.Status == (int)TeamInviteStatus.Pending));
        InviteRepository.Setup(r => r.CountEmailInvitesSince(It.IsAny<long>(), It.IsAny<DateTime>()))
            .Returns((long owner, DateTime since) => Invites.Count(i =>
                i.OwnerUserId == owner && i.Kind == (int)TeamInviteKind.Email && i.CreatedAt >= since));
        InviteRepository.Setup(r => r.ListPendingByOwner(It.IsAny<long>(), It.IsAny<DateTime>()))
            .Returns((long owner, DateTime since) => Invites
                .Where(i => i.OwnerUserId == owner && i.Status == (int)TeamInviteStatus.Pending && i.ExpiresAt >= since)
                .OrderByDescending(i => i.CreatedAt).ToList());
        // Same filter as TeamInviteRepository.ListPendingForEmail (covered by TeamInviteRepositoryTests).
        InviteRepository.Setup(r => r.ListPendingForEmail(It.IsAny<string>(), It.IsAny<DateTime>()))
            .Returns((string email, DateTime now) => Invites
                .Where(i => i.Kind == (int)TeamInviteKind.Email && i.Status == (int)TeamInviteStatus.Pending
                            && i.Email == email && i.ExpiresAt > now)
                .OrderByDescending(i => i.CreatedAt).ThenByDescending(i => i.TeamInviteId)
                .Select(i => { i.Owner = Users.GetValueOrDefault(i.OwnerUserId); return i; })
                .ToList());

        MemberRepository.Setup(r => r.Insert(It.IsAny<TeamMember>()))
            .Returns((TeamMember m) => { m.TeamMemberId = ++_nextMemberId; Members.Add(m); return m; });
        MemberRepository.Setup(r => r.Exists(It.IsAny<long>(), It.IsAny<long>()))
            .Returns((long owner, long member) => Members.Any(m => m.OwnerUserId == owner && m.MemberUserId == member));
        MemberRepository.Setup(r => r.CountByOwner(It.IsAny<long>()))
            .Returns((long owner) => Members.Count(m => m.OwnerUserId == owner));
        MemberRepository.Setup(r => r.ListByOwner(It.IsAny<long>()))
            .Returns((long owner) => Members.Where(m => m.OwnerUserId == owner)
                .Select(m => { m.Member = Users.GetValueOrDefault(m.MemberUserId); return m; }).ToList());
        MemberRepository.Setup(r => r.ListByMember(It.IsAny<long>()))
            .Returns((long member) => Members.Where(m => m.MemberUserId == member)
                .Select(m => { m.Owner = Users.GetValueOrDefault(m.OwnerUserId); return m; }).ToList());
        MemberRepository.Setup(r => r.Remove(It.IsAny<long>(), It.IsAny<long>()))
            .Returns((long owner, long member) =>
            {
                var removed = Members.RemoveAll(m => m.OwnerUserId == owner && m.MemberUserId == member) > 0;
                if (removed)
                    Permissions.RemoveAll(p => p.MemberUserId == member && Brands.Any(b => b.BrandId == p.BrandId && b.UserId == owner));
                return removed;
            });

        PermissionRepository.Setup(r => r.ListByOwner(It.IsAny<long>()))
            .Returns((long owner) => Permissions.Where(p => Brands.Any(b => b.BrandId == p.BrandId && b.UserId == owner)).ToList());
        PermissionRepository.Setup(r => r.ListByMember(It.IsAny<long>()))
            .Returns((long member) => Permissions.Where(p => p.MemberUserId == member).ToList());
        PermissionRepository.Setup(r => r.Exists(It.IsAny<long>(), It.IsAny<long>()))
            .Returns((long brandId, long member) => Permissions.Any(p => p.BrandId == brandId && p.MemberUserId == member));
        PermissionRepository.Setup(r => r.Replace(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<IEnumerable<long>>(), It.IsAny<DateTime>()))
            .Returns((long owner, long member, IEnumerable<long> brandIds, DateTime now) =>
            {
                Permissions.RemoveAll(p => p.MemberUserId == member && Brands.Any(b => b.BrandId == p.BrandId && b.UserId == owner));
                var added = brandIds.Select(id => new BrandWritePermission { BrandId = id, MemberUserId = member, GrantedAt = now }).ToList();
                Permissions.AddRange(added);
                return added;
            });

        MemberRepository.Setup(r => r.Get(It.IsAny<long>(), It.IsAny<long>()))
            .Returns((long owner, long member) => Members
                .Where(m => m.OwnerUserId == owner && m.MemberUserId == member)
                .Select(m => { m.Member = Users.GetValueOrDefault(m.MemberUserId); return m; })
                .FirstOrDefault());
        MemberRepository.Setup(r => r.ListOwnerIdsByMember(It.IsAny<long>()))
            .Returns((long member) => Members.Where(m => m.MemberUserId == member).Select(m => m.OwnerUserId).ToList());

        BrandRepository.Setup(r => r.ListByUser(It.IsAny<long>()))
            .Returns((long owner) => Brands.Where(b => b.UserId == owner).ToList());

        Images.Setup(i => i.GetImageUrl(It.IsAny<string>()))
            .Returns<string>(key => string.IsNullOrEmpty(key) ? null : "https://cdn.viralt.test/" + key);
    }

    public DateTime Now => Clock.NowUnspecified;

    public User AddUser(long id, string email, string name = null, bool confirmed = true)
    {
        var user = new User
        {
            UserId = id,
            Name = name,
            Email = email,
            IsActive = true,
            EmailConfirmedAt = confirmed ? Now.AddDays(-10) : null
        };
        Users[id] = user;
        return user;
    }

    public Brand AddBrand(long id, long ownerId, string name, string logo = null)
    {
        var brand = new Brand { BrandId = id, UserId = ownerId, Name = name, LogoImage = logo };
        Brands.Add(brand);
        return brand;
    }

    public TeamMember AddMember(long ownerId, long memberId, params long[] writeBrandIds)
    {
        var member = new TeamMember { TeamMemberId = ++_nextMemberId, OwnerUserId = ownerId, MemberUserId = memberId, CreatedAt = Now.AddDays(-1) };
        Members.Add(member);
        foreach (var brandId in writeBrandIds)
            Permissions.Add(new BrandWritePermission { BrandId = brandId, MemberUserId = memberId, GrantedAt = Now });
        return member;
    }

    /// <summary>Stores an invite directly and returns its value.</summary>
    public string AddInvite(long ownerId, TeamInviteKind kind, string email = null, int? maxUses = null,
        DateTime? expiresAt = null, Action<TeamInvite> configure = null)
    {
        var (invite, value) = TeamInvite.Create(ownerId, kind, email, maxUses, expiresAt ?? Now.AddDays(7), Now);
        invite.TeamInviteId = ++_nextInviteId;
        configure?.Invoke(invite);
        Invites.Add(invite);
        return value;
    }

    public EmailNotificationService Notifications()
    {
        var mailer = new Mock<IMailerSendAppService>();
        mailer.Setup(m => m.SendMail(It.IsAny<MailerInfo>()))
            .Returns<MailerInfo>(mail =>
            {
                if (FailSend)
                    return Task.FromException<MailerSendResult>(new MailerSendException("MailerSend: falha", HttpStatusCode.InternalServerError));
                Sent.Add(mail);
                return Task.FromResult(new MailerSendResult { MessageId = "msg" });
            });
        var frontend = Options.Create(new FrontendSetting { BaseUrl = BaseUrl });
        return new EmailNotificationService(new EmailTemplateService(frontend), mailer.Object, frontend, NotificationLog);
    }

    public TeamInviteService InviteService(string frontendBaseUrl = BaseUrl) => new(
        InviteRepository.Object, MemberRepository.Object, UserRepository.Object, Notifications(),
        new InviteEmailInputValidator(), new InviteLinkInputValidator(Options.Create(Settings)), PlanLimits,
        Options.Create(Settings), Options.Create(new FrontendSetting { BaseUrl = frontendBaseUrl }), Clock, InviteLog);

    public TeamService TeamService() => new(
        MemberRepository.Object, PermissionRepository.Object, InviteRepository.Object, BrandRepository.Object,
        Images.Object, PlanService, Clock);

    public static T WithUser<T>(T controller, long userId) where T : ControllerBase
    {
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("sub", userId.ToString()) }, "Bearer"))
            }
        };
        return controller;
    }

    public TeamController TeamController(long userId) => WithUser(new TeamController(TeamService(), InviteService()), userId);

    public TeamInviteController TeamInviteController(long? userId = null)
    {
        var controller = new TeamInviteController(InviteService());
        if (userId.HasValue)
            return WithUser(controller, userId.Value);
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
        return controller;
    }
}
