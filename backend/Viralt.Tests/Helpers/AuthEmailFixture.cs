using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Moq;
using Viralt.API.Controllers;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.DTO.MailerSend;
using Viralt.DTO.Settings;
using Viralt.Infra.AppServices;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;
using Viralt.Infra.Repository;

namespace Viralt.Tests.Helpers;

/// <summary>
/// Feature 010 — organizer e-mails wired as in production: real <see cref="AuthService"/>,
/// <see cref="EmailConfirmationService"/> (tokens in an in-memory <see cref="ViraltContext"/>),
/// <see cref="EmailNotificationService"/> and <see cref="EmailTemplateService"/>; users and password
/// reset tokens in memory (mocked repositories); only the MailerSend provider is faked
/// (<see cref="Sent"/>, <see cref="Attempts"/>, <see cref="FailWhen"/>).
/// </summary>
public sealed class AuthEmailFixture : IDisposable
{
    public const string BaseUrl = "https://app.viralt.test";
    public const string Password = "Senha123";
    public const string NewPassword = "NovaSenha456";

    // 2026-12-07 15:00 UTC = 12:00 in Brasília.
    public static readonly DateTimeOffset Start = new(2026, 12, 7, 15, 0, 0, TimeSpan.Zero);

    private long _nextUserId = 100;

    public ViraltContext Context { get; }
    public FixedTimeProvider Clock { get; } = new(Start);
    public MemoryCache Cache { get; } = new(new MemoryCacheOptions());
    public Dictionary<long, User> Users { get; } = new();
    public Dictionary<string, PasswordResetToken> ResetTokens { get; } = new();
    public List<MailerInfo> Sent { get; } = new();
    public List<MailerInfo> Attempts { get; } = new();
    public Func<MailerInfo, bool> FailWhen { get; set; } = _ => false;
    public ListLogger<EmailNotificationService> NotificationLog { get; } = new();
    public ListLogger<AuthService> AuthLog { get; } = new();

    public Mock<IUserRepository<User>> UserRepository { get; } = new();
    public Mock<IPasswordResetTokenRepository<PasswordResetToken>> ResetRepository { get; } = new();
    public EmailConfirmationTokenRepository Tokens { get; }
    public EmailConfirmationService Confirmation { get; }
    public AuthService Auth { get; }

    public AuthEmailFixture()
    {
        var options = new DbContextOptionsBuilder<ViraltContext>()
            .UseInMemoryDatabase($"viralt-auth-email-{Guid.NewGuid():N}")
            .Options;
        Context = new ViraltContext(options);
        Tokens = new EmailConfirmationTokenRepository(Context);

        UserRepository.Setup(r => r.GetByIdAsync(It.IsAny<long>()))
            .ReturnsAsync((long id) => Users.TryGetValue(id, out var u) ? u : null);
        UserRepository.Setup(r => r.GetByEmailAsync(It.IsAny<string>()))
            .ReturnsAsync((string email) => Users.Values.FirstOrDefault(u => u.Email == email));
        UserRepository.Setup(r => r.ExistsEmailAsync(It.IsAny<string>(), It.IsAny<long?>()))
            .ReturnsAsync((string email, long? except) => Users.Values.Any(u => u.Email == email && u.UserId != except));
        UserRepository.Setup(r => r.InsertAsync(It.IsAny<User>()))
            .ReturnsAsync((User u) => { u.UserId = ++_nextUserId; Users[u.UserId] = u; return u; });
        UserRepository.Setup(r => r.UpdateAsync(It.IsAny<User>()))
            .ReturnsAsync((User u) => { Users[u.UserId] = u; return u; });

        ResetRepository.Setup(r => r.GetByTokenHashAsync(It.IsAny<string>()))
            .ReturnsAsync((string hash) => ResetTokens.TryGetValue(hash, out var t) ? t : null);
        ResetRepository.Setup(r => r.ListActiveByUserAsync(It.IsAny<long>(), It.IsAny<DateTime>()))
            .ReturnsAsync((long userId, DateTime now) => ResetTokens.Values.Where(t => t.UserId == userId && t.IsActive(now)).ToList());
        ResetRepository.Setup(r => r.InsertAsync(It.IsAny<PasswordResetToken>()))
            .ReturnsAsync((PasswordResetToken t) => { ResetTokens[t.TokenHash] = t; return t; });
        ResetRepository.Setup(r => r.UpdateAsync(It.IsAny<PasswordResetToken>()))
            .ReturnsAsync((PasswordResetToken t) => t);

        var hash = new Mock<IPasswordHashAppService>();
        hash.Setup(h => h.Hash(It.IsAny<string>())).Returns<string>(p => "HASH:" + p);
        hash.Setup(h => h.Verify(It.IsAny<string>(), It.IsAny<string>()))
            .Returns<string, string>((stored, p) => (stored == "HASH:" + p, false));

        var tokenService = new Mock<ITokenService>();
        tokenService
            .Setup(t => t.Generate(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IEnumerable<string>>()))
            .Returns(("jwt-token", Start.UtcDateTime.AddDays(90)));

        var mailer = new Mock<IMailerSendAppService>();
        mailer.Setup(m => m.SendMail(It.IsAny<MailerInfo>()))
            .Returns<MailerInfo>(mail =>
            {
                Attempts.Add(mail);
                if (FailWhen(mail))
                    return Task.FromException<MailerSendResult>(
                        new MailerSendException("MailerSend: limite de requisições por minuto atingido", (HttpStatusCode)429, 30));
                Sent.Add(mail);
                return Task.FromResult(new MailerSendResult { MessageId = "msg" });
            });

        var notifications = new EmailNotificationService(
            new EmailTemplateService(Options.Create(new FrontendSetting { BaseUrl = BaseUrl })),
            mailer.Object, Options.Create(new FrontendSetting { BaseUrl = BaseUrl }), NotificationLog);

        // Only the token part of the confirmation service is used by the organizer flows.
        Confirmation = new EmailConfirmationService(Tokens, null, null, null, null, null, notifications, Cache, Clock);

        Auth = new AuthService(UserRepository.Object, ResetRepository.Object, hash.Object, tokenService.Object,
            notifications, Confirmation, AuthLog, Clock, Cache);
    }

    public void Dispose()
    {
        Context.Dispose();
        Cache.Dispose();
    }

    public User AddUser(string email = "ana@example.com", DateTime? confirmedAt = null, bool active = true)
    {
        var created = Clock.NowUnspecified.AddDays(-30);
        var user = new User
        {
            UserId = ++_nextUserId,
            Name = "Ana",
            Email = email,
            PasswordHash = "HASH:" + Password,
            IsActive = active,
            CreatedAt = created,
            UpdatedAt = created,
            EmailConfirmedAt = confirmedAt
        };
        Users[user.UserId] = user;
        return user;
    }

    public AuthController Controller(long? userId = null)
    {
        var controller = new AuthController(Auth);
        var identity = userId.HasValue
            ? new ClaimsIdentity(new[] { new Claim("sub", userId.Value.ToString()) }, "Bearer")
            : new ClaimsIdentity();
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
        };
        return controller;
    }

    public static string TemplateOf(MailerInfo mail) => mail.Tags?.FirstOrDefault();

    /// <summary>Value of <paramref name="parameter"/> (<c>code</c>, <c>token</c>) in the first link of the text version.</summary>
    public static string LinkParameter(MailerInfo mail, string parameter)
    {
        var match = Regex.Match(mail.Text ?? string.Empty, $@"[?&]{parameter}=([A-Za-z0-9_\-%]+)");
        Assert.True(match.Success, $"The e-mail has no link with {parameter}.");
        return Uri.UnescapeDataString(match.Groups[1].Value);
    }
}
