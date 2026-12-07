using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Viralt.API.Controllers;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Services;
using Viralt.DTO.Auth;
using Viralt.DTO.Campaign;
using Viralt.DTO.Email;
using Viralt.DTO.MailerSend;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Migrations;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T034 (feature 010, US4, research R6) and T038 (US5) — organizer e-mails of <see cref="AuthService"/>:
/// the registration sends exactly one e-mail (<c>account-welcome</c>) and never fails because of it;
/// confirm-email (ok, expired, used, invalid); resend (1/min, 5/h, already confirmed, send failure);
/// an e-mail change resets the confirmation and sends <c>account-confirm-email</c>; accounts created
/// before the feature are confirmed; login/me expose <c>emailConfirmed</c>; nothing is blocked while
/// unconfirmed. Password: same answer whether the e-mail exists, <c>password-reset</c> from the
/// template, <c>password-changed</c> after change and reset (Brasília time, recovery page only, no
/// direct access link), send failures never change the answer. Real services over
/// <see cref="AuthEmailFixture"/>.
/// </summary>
public class AuthServiceEmailTests : IDisposable
{
    private const string AccountConfirmPrefix = AuthEmailFixture.BaseUrl + "/account/confirm-email?code=";
    private const string ExpectedChangedAt = "07/12/2026 às 12:00 (horário de Brasília)";

    private readonly AuthEmailFixture _f = new();

    public void Dispose() => _f.Dispose();

    private Task<AuthResult> Register(string email = "nova@example.com") =>
        _f.Auth.RegisterAsync(new RegisterInfo { Name = "Nova Conta", Email = email, Password = AuthEmailFixture.Password });

    private static string Code(MailerInfo mail) => AuthEmailFixture.LinkParameter(mail, "code");

    // ---------- registration ----------

    [Fact]
    public async Task RegisterAsync_ShouldSendExactlyOneWelcomeEmailWithTheConfirmationLink()
    {
        var result = await Register(" Nova@Example.com ");

        Assert.False(result.User.EmailConfirmed);
        var mail = Assert.Single(_f.Sent);
        Assert.Equal(EmailTemplateIds.ACCOUNT_WELCOME, AuthEmailFixture.TemplateOf(mail));
        Assert.Equal("nova@example.com", Assert.Single(mail.To).Email);
        Assert.Equal("Boas-vindas ao Viralt! Confirme seu e-mail", mail.Subject);
        var code = Code(mail);
        Assert.Contains(AccountConfirmPrefix + code, mail.Html);
        Assert.Contains(AccountConfirmPrefix + code, mail.Text);

        var token = Assert.Single(_f.Context.EmailConfirmationTokens);
        Assert.Equal((int)EmailConfirmationPurpose.Account, token.Purpose);
        Assert.Equal(result.User.UserId, token.UserId);
        Assert.Null(token.ClientId);
        Assert.Equal("nova@example.com", token.Email);
        Assert.Equal(EmailConfirmationService.HashCode(code), token.TokenHash);
        Assert.Equal(TimeSpan.FromHours(24), token.ExpiresAt - token.CreatedAt);
        Assert.Null(_f.Users[result.User.UserId].EmailConfirmedAt);
    }

    [Fact]
    public async Task RegisterAsync_ShouldStillCreateTheAccount_WhenTheEmailProviderFails()
    {
        _f.FailWhen = _ => true;

        var result = await Register();

        Assert.Equal("jwt-token", result.Token);
        Assert.Contains(result.User.UserId, _f.Users.Keys);
        Assert.Single(_f.Attempts);
        Assert.Empty(_f.Sent);
        var code = Code(_f.Attempts[0]);
        Assert.Contains(EmailTemplateIds.ACCOUNT_WELCOME, _f.NotificationLog.AllText);
        Assert.DoesNotContain(code, _f.NotificationLog.AllText + _f.AuthLog.AllText);
    }

    [Fact]
    public async Task RegisterAsync_ShouldSendNoEmail_WhenTheEmailIsAlreadyInUse()
    {
        _f.AddUser("nova@example.com");

        await Assert.ThrowsAsync<ConflictException>(() => Register());

        Assert.Empty(_f.Attempts);
    }

    // ---------- confirm-email ----------

    [Fact]
    public async Task ConfirmEmailAsync_ShouldConfirmTheAccount_WhenLinkIsValid()
    {
        var registered = await Register();
        _f.Clock.Advance(TimeSpan.FromHours(23));

        var result = await _f.Auth.ConfirmEmailAsync(Code(_f.Sent[0]));

        Assert.True(result.Sucesso);
        Assert.Null(result.Code);
        Assert.Null(result.CampaignSlug);
        var user = _f.Users[registered.User.UserId];
        Assert.Equal(_f.Clock.NowUnspecified, user.EmailConfirmedAt);
        Assert.True((await _f.Auth.GetMeAsync(user.UserId)).EmailConfirmed);
    }

    [Fact]
    public async Task ConfirmEmailAsync_ShouldRefuseExpired_After24Hours()
    {
        var registered = await Register();
        _f.Clock.Advance(TimeSpan.FromHours(24));

        var result = await _f.Auth.ConfirmEmailAsync(Code(_f.Sent[0]));

        Assert.False(result.Sucesso);
        Assert.Equal(EntryCompletionCodes.CONFIRMATION_LINK_EXPIRED, result.Code);
        Assert.Null(_f.Users[registered.User.UserId].EmailConfirmedAt);
    }

    [Fact]
    public async Task ConfirmEmailAsync_ShouldRefuseUsed_WhenLinkIsOpenedTwice()
    {
        await Register();
        var code = Code(_f.Sent[0]);
        await _f.Auth.ConfirmEmailAsync(code);

        var second = await _f.Auth.ConfirmEmailAsync(code);

        Assert.Equal(EntryCompletionCodes.CONFIRMATION_LINK_USED, second.Code);
    }

    [Theory]
    [InlineData("tampered")]
    [InlineData("unknown")]
    [InlineData("participant")]
    [InlineData("")]
    [InlineData(null)]
    public async Task ConfirmEmailAsync_ShouldRefuseInvalid_WhenCodeIsNotAValidAccountLink(string scenario)
    {
        var registered = await Register();
        var code = Code(_f.Sent[0]);
        var sent = scenario switch
        {
            "tampered" => code[..^1] + (code[^1] == 'A' ? 'B' : 'A'),
            "unknown" => EmailConfirmationService.GenerateCode(),
            "participant" => await _f.Confirmation.CreateTokenAsync(EmailConfirmationPurpose.Participant, 1, "nova@example.com"),
            _ => scenario
        };

        var result = await _f.Auth.ConfirmEmailAsync(sent);

        Assert.False(result.Sucesso);
        Assert.Equal(EntryCompletionCodes.INVALID_CONFIRMATION_LINK, result.Code);
        Assert.Null(_f.Users[registered.User.UserId].EmailConfirmedAt);
    }

    // ---------- resend ----------

    [Fact]
    public async Task ResendConfirmationAsync_ShouldBeLimitedToOnePerMinute_CountingTheWelcome()
    {
        var registered = await Register();
        _f.Clock.Advance(TimeSpan.FromSeconds(15));

        var limited = await _f.Auth.ResendConfirmationAsync(registered.User.UserId);
        _f.Clock.Advance(TimeSpan.FromSeconds(45));
        var accepted = await _f.Auth.ResendConfirmationAsync(registered.User.UserId);

        Assert.False(limited.Sucesso);
        Assert.Equal(EntryCompletionCodes.CONFIRMATION_RATE_LIMITED, limited.Code);
        Assert.Equal(45, limited.RetryAfterSeconds);
        Assert.True(accepted.Sucesso);
        Assert.Equal(2, _f.Sent.Count);
        Assert.Equal(EmailTemplateIds.ACCOUNT_CONFIRM_EMAIL, AuthEmailFixture.TemplateOf(_f.Sent[1]));
    }

    [Fact]
    public async Task ResendConfirmationAsync_ShouldBeLimitedToFivePerHour()
    {
        var registered = await Register(); // 1st e-mail at t0
        for (var i = 1; i <= 4; i++)
        {
            _f.Clock.Advance(TimeSpan.FromMinutes(1));
            Assert.True((await _f.Auth.ResendConfirmationAsync(registered.User.UserId)).Sucesso);
        }
        _f.Clock.Advance(TimeSpan.FromMinutes(1)); // t0 + 5 min

        var sixth = await _f.Auth.ResendConfirmationAsync(registered.User.UserId);

        Assert.Equal(EntryCompletionCodes.CONFIRMATION_RATE_LIMITED, sixth.Code);
        Assert.Equal(55 * 60, sixth.RetryAfterSeconds);
        Assert.Equal(5, _f.Sent.Count);

        _f.Clock.Advance(TimeSpan.FromMinutes(55));
        Assert.True((await _f.Auth.ResendConfirmationAsync(registered.User.UserId)).Sucesso);
    }

    [Fact]
    public async Task ResendConfirmationAsync_ShouldInvalidateThePreviousLink()
    {
        var registered = await Register();
        var first = Code(_f.Sent[0]);
        _f.Clock.Advance(TimeSpan.FromMinutes(2));
        await _f.Auth.ResendConfirmationAsync(registered.User.UserId);

        Assert.Equal(EntryCompletionCodes.CONFIRMATION_LINK_USED, (await _f.Auth.ConfirmEmailAsync(first)).Code);
        Assert.True((await _f.Auth.ConfirmEmailAsync(Code(_f.Sent[1]))).Sucesso);
    }

    [Fact]
    public async Task ResendConfirmationAsync_ShouldRefuseAlreadyConfirmed_WithoutSending()
    {
        var user = _f.AddUser(confirmedAt: AuthEmailFixture.Start.UtcDateTime.AddDays(-1));

        var result = await _f.Auth.ResendConfirmationAsync(user.UserId);

        Assert.False(result.Sucesso);
        Assert.Equal(EntryCompletionCodes.EMAIL_ALREADY_CONFIRMED, result.Code);
        Assert.Empty(_f.Attempts);
    }

    [Fact]
    public async Task ResendConfirmationAsync_ShouldReturnSendFailed_WhenProviderFails()
    {
        var user = _f.AddUser();
        _f.FailWhen = _ => true;

        var result = await _f.Auth.ResendConfirmationAsync(user.UserId);

        Assert.False(result.Sucesso);
        Assert.Equal(EntryCompletionCodes.SEND_FAILED, result.Code);
        Assert.DoesNotContain(Code(_f.Attempts[0]), _f.NotificationLog.AllText);
    }

    // ---------- e-mail change ----------

    [Fact]
    public async Task UpdateProfileAsync_ShouldResetConfirmationAndSendConfirmEmail_WhenEmailChanges()
    {
        var user = _f.AddUser(confirmedAt: AuthEmailFixture.Start.UtcDateTime.AddDays(-10));

        var result = await _f.Auth.UpdateProfileAsync(user.UserId, new UpdateProfileInfo { Name = "Ana", Email = "Nova@Example.com" });

        Assert.False(result.EmailConfirmed);
        Assert.Null(_f.Users[user.UserId].EmailConfirmedAt);
        var mail = Assert.Single(_f.Sent);
        Assert.Equal(EmailTemplateIds.ACCOUNT_CONFIRM_EMAIL, AuthEmailFixture.TemplateOf(mail));
        Assert.Equal("nova@example.com", Assert.Single(mail.To).Email);
        Assert.Equal("nova@example.com", Assert.Single(_f.Context.EmailConfirmationTokens).Email);

        Assert.True((await _f.Auth.ConfirmEmailAsync(Code(mail))).Sucesso);
        Assert.NotNull(_f.Users[user.UserId].EmailConfirmedAt);
    }

    [Fact]
    public async Task UpdateProfileAsync_ShouldKeepConfirmationAndSendNothing_WhenEmailOnlyChangesCase()
    {
        var confirmedAt = AuthEmailFixture.Start.UtcDateTime.AddDays(-10);
        var user = _f.AddUser(confirmedAt: confirmedAt);

        var result = await _f.Auth.UpdateProfileAsync(user.UserId, new UpdateProfileInfo { Name = "Ana Maria", Email = " ANA@example.com " });

        Assert.True(result.EmailConfirmed);
        Assert.Equal(confirmedAt, _f.Users[user.UserId].EmailConfirmedAt);
        Assert.Empty(_f.Attempts);
    }

    [Fact]
    public async Task ConfirmEmailAsync_ShouldRefuse_ALinkSentToThePreviousEmail()
    {
        var registered = await Register("antigo@example.com");
        var oldCode = Code(_f.Sent[0]);
        // The account e-mail changes without going through the profile (e.g. by support).
        _f.Users[registered.User.UserId].Email = "novo@example.com";

        var result = await _f.Auth.ConfirmEmailAsync(oldCode);

        Assert.Equal(EntryCompletionCodes.INVALID_CONFIRMATION_LINK, result.Code);
        Assert.Null(_f.Users[registered.User.UserId].EmailConfirmedAt);
    }

    // ---------- accounts before the feature, login/me, nothing blocked ----------

    [Fact]
    public void Migration_ShouldMarkExistingAccountsAsConfirmedWithTheirCreationDate()
    {
        var migration = new AddTransactionalEmails();
        migration.ActiveProvider = "Npgsql.EntityFrameworkCore.PostgreSQL";

        var sql = migration.UpOperations.OfType<SqlOperation>().Select(o => o.Sql).ToList();
        var addColumn = migration.UpOperations.OfType<AddColumnOperation>()
            .Single(o => o.Table == "users" && o.Name == "email_confirmed_at");

        Assert.True(addColumn.IsNullable);
        Assert.Contains(sql, s => s.Contains("UPDATE users SET email_confirmed_at = created_at"));
    }

    [Fact]
    public async Task LoginAndMe_ShouldReportEmailConfirmed_ForAnAccountCreatedBeforeTheFeature()
    {
        var user = _f.AddUser();
        user.EmailConfirmedAt = user.CreatedAt; // what the migration does

        var login = await _f.Auth.LoginAsync(new LoginInfo { Email = user.Email, Password = AuthEmailFixture.Password });
        var me = await _f.Auth.GetMeAsync(user.UserId);

        Assert.True(login.User.EmailConfirmed);
        Assert.True(me.EmailConfirmed);
    }

    [Fact]
    public async Task UnconfirmedAccount_ShouldLoginReadAndUpdateProfileAndChangePassword()
    {
        var user = _f.AddUser();

        var login = await _f.Auth.LoginAsync(new LoginInfo { Email = user.Email, Password = AuthEmailFixture.Password });
        var me = await _f.Auth.GetMeAsync(user.UserId);
        var profile = await _f.Auth.UpdateProfileAsync(user.UserId, new UpdateProfileInfo { Name = "Ana Clara", Email = user.Email });
        await _f.Auth.ChangePasswordAsync(user.UserId, new ChangePasswordInfo
        {
            CurrentPassword = AuthEmailFixture.Password,
            NewPassword = AuthEmailFixture.NewPassword
        });

        Assert.Equal("jwt-token", login.Token);
        Assert.False(login.User.EmailConfirmed);
        Assert.False(me.EmailConfirmed);
        Assert.Equal("Ana Clara", profile.Name);
        Assert.Equal("HASH:" + AuthEmailFixture.NewPassword, _f.Users[user.UserId].PasswordHash);
    }

    [Fact]
    public void NoEndpoint_ShouldRequireAConfirmedEmail()
    {
        // Clarification Q2: confirmation never blocks a route (no authorization policy about e-mail).
        var policies = typeof(AuthController).Assembly.GetTypes()
            .Where(t => typeof(Microsoft.AspNetCore.Mvc.ControllerBase).IsAssignableFrom(t))
            .SelectMany(t => t.GetCustomAttributes(typeof(AuthorizeAttribute), true)
                .Concat(t.GetMethods().SelectMany(m => m.GetCustomAttributes(typeof(AuthorizeAttribute), true))))
            .Cast<AuthorizeAttribute>()
            .Select(a => a.Policy)
            .Where(p => !string.IsNullOrEmpty(p))
            .ToList();

        Assert.DoesNotContain(policies, p => p.Contains("mail", StringComparison.OrdinalIgnoreCase)
                                             || p.Contains("confirm", StringComparison.OrdinalIgnoreCase));
    }

    // ---------- T038: forgot / reset / change password ----------

    [Fact]
    public async Task ForgotPasswordAsync_ShouldSendPasswordResetFromTheTemplate_WithSingleUseLink()
    {
        var user = _f.AddUser();

        await _f.Auth.ForgotPasswordAsync(new ForgotPasswordInfo { Email = " ANA@example.com " });

        var mail = Assert.Single(_f.Sent);
        Assert.Equal(EmailTemplateIds.PASSWORD_RESET, AuthEmailFixture.TemplateOf(mail));
        Assert.Equal("Redefina sua senha do Viralt", mail.Subject);
        Assert.Equal(user.Email, Assert.Single(mail.To).Email);
        var token = AuthEmailFixture.LinkParameter(mail, "token");
        Assert.Contains($"{AuthEmailFixture.BaseUrl}/account/reset-password?token={token}", mail.Html);
        var stored = Assert.Single(_f.ResetTokens.Values);
        Assert.Equal(AuthService.HashResetToken(token), stored.TokenHash);
        Assert.Equal(TimeSpan.FromHours(1), stored.ExpiresAt - stored.CreatedAt);
    }

    [Theory]
    [InlineData("nao-existe@example.com")]
    [InlineData("inativa@example.com")]
    [InlineData("")]
    public async Task ForgotPasswordAsync_ShouldSendNothing_WhenAccountDoesNotExistOrIsInactive(string email)
    {
        _f.AddUser("inativa@example.com", active: false);

        await _f.Auth.ForgotPasswordAsync(new ForgotPasswordInfo { Email = email });

        Assert.Empty(_f.Attempts);
        Assert.Empty(_f.ResetTokens);
    }

    [Fact]
    public async Task ForgotPasswordAsync_ShouldNotThrowNorLogTheToken_WhenProviderFails()
    {
        _f.AddUser();
        _f.FailWhen = _ => true;

        await _f.Auth.ForgotPasswordAsync(new ForgotPasswordInfo { Email = "ana@example.com" });

        var token = AuthEmailFixture.LinkParameter(Assert.Single(_f.Attempts), "token");
        Assert.Contains(EmailTemplateIds.PASSWORD_RESET, _f.NotificationLog.AllText);
        Assert.DoesNotContain(token, _f.NotificationLog.AllText + _f.AuthLog.AllText);
    }

    [Fact]
    public async Task ChangePasswordAsync_ShouldSendPasswordChangedNotice_WithoutDirectAccessLink()
    {
        var user = _f.AddUser();

        await _f.Auth.ChangePasswordAsync(user.UserId, new ChangePasswordInfo
        {
            CurrentPassword = AuthEmailFixture.Password,
            NewPassword = AuthEmailFixture.NewPassword
        });

        AssertPasswordChangedNotice(Assert.Single(_f.Sent), user.Email);
    }

    [Fact]
    public async Task ChangePasswordAsync_ShouldSendNothing_WhenCurrentPasswordIsWrong()
    {
        var user = _f.AddUser();

        await Assert.ThrowsAsync<DomainValidationException>(() => _f.Auth.ChangePasswordAsync(user.UserId,
            new ChangePasswordInfo { CurrentPassword = "Errada123", NewPassword = AuthEmailFixture.NewPassword }));

        Assert.Empty(_f.Attempts);
    }

    [Fact]
    public async Task ChangePasswordAsync_ShouldStillChangeThePassword_WhenProviderFails()
    {
        var user = _f.AddUser();
        _f.FailWhen = _ => true;

        await _f.Auth.ChangePasswordAsync(user.UserId, new ChangePasswordInfo
        {
            CurrentPassword = AuthEmailFixture.Password,
            NewPassword = AuthEmailFixture.NewPassword
        });

        Assert.Equal("HASH:" + AuthEmailFixture.NewPassword, _f.Users[user.UserId].PasswordHash);
        Assert.Single(_f.Attempts);
    }

    [Fact]
    public async Task ResetPasswordAsync_ShouldSendPasswordChangedNotice_AfterTheReset()
    {
        var user = _f.AddUser();
        await _f.Auth.ForgotPasswordAsync(new ForgotPasswordInfo { Email = user.Email });
        var token = AuthEmailFixture.LinkParameter(_f.Sent[0], "token");

        await _f.Auth.ResetPasswordAsync(new ResetPasswordInfo { Token = token, NewPassword = AuthEmailFixture.NewPassword });

        Assert.Equal(2, _f.Sent.Count);
        AssertPasswordChangedNotice(_f.Sent[1], user.Email);
        Assert.Equal("HASH:" + AuthEmailFixture.NewPassword, _f.Users[user.UserId].PasswordHash);
    }

    [Fact]
    public async Task ResetPasswordAsync_ShouldSendNothing_WhenTheLinkIsInvalid()
    {
        _f.AddUser();

        await Assert.ThrowsAsync<DomainValidationException>(() =>
            _f.Auth.ResetPasswordAsync(new ResetPasswordInfo { Token = "invalido", NewPassword = AuthEmailFixture.NewPassword }));

        Assert.Empty(_f.Attempts);
    }

    private static void AssertPasswordChangedNotice(MailerInfo mail, string email)
    {
        Assert.Equal(EmailTemplateIds.PASSWORD_CHANGED, AuthEmailFixture.TemplateOf(mail));
        Assert.Equal("Sua senha do Viralt foi alterada", mail.Subject);
        Assert.Equal(email, Assert.Single(mail.To).Email);
        Assert.Contains(ExpectedChangedAt, mail.Text);
        Assert.Contains(ExpectedChangedAt, mail.Html);
        Assert.Contains(AuthEmailFixture.BaseUrl + "/account/recovery-password", mail.Text);
        Assert.Contains($"href=\"{AuthEmailFixture.BaseUrl}/account/recovery-password\"", mail.Html);
        foreach (var body in new[] { mail.Html, mail.Text })
        {
            Assert.DoesNotContain("reset-password", body);
            Assert.DoesNotContain("confirm-email", body);
            Assert.DoesNotContain("token=", body);
            Assert.DoesNotContain("code=", body);
            Assert.DoesNotContain(AuthEmailFixture.NewPassword, body);
        }
    }
}
