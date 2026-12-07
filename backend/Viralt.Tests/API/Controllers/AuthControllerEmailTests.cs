using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Viralt.API.Controllers;
using Viralt.DTO.Auth;
using Viralt.DTO.Campaign;
using Viralt.DTO.Email;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.API.Controllers;

/// <summary>
/// T034/T038 (feature 010, contracts/api.md §1) — HTTP answers of the organizer e-mail endpoints of
/// <see cref="AuthController"/> over the real <see cref="Viralt.Domain.Services.AuthService"/>:
/// <c>confirm-email</c> (200 / 400 with code), <c>resend-confirmation</c> (200, 400 already confirmed,
/// 429 with <c>retryAfterSeconds</c>, 502 send failure), <c>forgot-password</c> with the same answer
/// for existing and unknown e-mails and when the provider fails.
/// </summary>
public class AuthControllerEmailTests : IDisposable
{
    private readonly AuthEmailFixture _f = new();

    public void Dispose() => _f.Dispose();

    private static (int Status, string Json) Snapshot(IActionResult result)
    {
        var objectResult = Assert.IsAssignableFrom<ObjectResult>(result);
        return (objectResult.StatusCode ?? 200, JsonSerializer.Serialize(objectResult.Value));
    }

    [Fact]
    public async Task ConfirmEmail_ShouldAnswer200_WhenLinkIsValid_And400WithCode_WhenUsed()
    {
        await _f.Auth.RegisterAsync(new RegisterInfo { Name = "Nova", Email = "nova@example.com", Password = AuthEmailFixture.Password });
        var code = AuthEmailFixture.LinkParameter(_f.Sent[0], "code");
        var controller = _f.Controller();

        var ok = await controller.ConfirmEmail(new ConfirmEmailRequest { Code = code });
        var used = await controller.ConfirmEmail(new ConfirmEmailRequest { Code = code });

        Assert.True(Assert.IsType<ConfirmEmailResult>(Assert.IsType<OkObjectResult>(ok).Value).Sucesso);
        var bad = Assert.IsType<ConfirmEmailResult>(Assert.IsType<BadRequestObjectResult>(used).Value);
        Assert.Equal(EntryCompletionCodes.CONFIRMATION_LINK_USED, bad.Code);
        Assert.False(string.IsNullOrWhiteSpace(bad.Mensagem));
    }

    [Fact]
    public async Task ConfirmEmail_ShouldAnswer400Invalid_WhenBodyIsEmpty()
    {
        var result = await _f.Controller().ConfirmEmail(null);

        var bad = Assert.IsType<ConfirmEmailResult>(Assert.IsType<BadRequestObjectResult>(result).Value);
        Assert.Equal(EntryCompletionCodes.INVALID_CONFIRMATION_LINK, bad.Code);
    }

    [Fact]
    public async Task ResendConfirmation_ShouldAnswer200_ThenAnswer429WithRetryAfter()
    {
        var user = _f.AddUser();
        var controller = _f.Controller(user.UserId);

        var first = await controller.ResendConfirmation();
        var second = await controller.ResendConfirmation();

        Assert.True(Assert.IsType<EmailSendResult>(Assert.IsType<OkObjectResult>(first).Value).Sucesso);
        var limited = Assert.IsType<ObjectResult>(second);
        Assert.Equal(StatusCodes.Status429TooManyRequests, limited.StatusCode);
        var body = Assert.IsType<EmailSendResult>(limited.Value);
        Assert.Equal(EntryCompletionCodes.CONFIRMATION_RATE_LIMITED, body.Code);
        Assert.Equal(60, body.RetryAfterSeconds);
        Assert.Contains("\"retryAfterSeconds\":60", JsonSerializer.Serialize(body));
    }

    [Fact]
    public async Task ResendConfirmation_ShouldAnswer400_WhenAlreadyConfirmed()
    {
        var user = _f.AddUser(confirmedAt: AuthEmailFixture.Start.UtcDateTime.AddDays(-3));

        var result = await _f.Controller(user.UserId).ResendConfirmation();

        var body = Assert.IsType<EmailSendResult>(Assert.IsType<BadRequestObjectResult>(result).Value);
        Assert.Equal(EntryCompletionCodes.EMAIL_ALREADY_CONFIRMED, body.Code);
    }

    [Fact]
    public async Task ResendConfirmation_ShouldAnswer502_WhenProviderFails()
    {
        var user = _f.AddUser();
        _f.FailWhen = _ => true;

        var result = await _f.Controller(user.UserId).ResendConfirmation();

        var failed = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status502BadGateway, failed.StatusCode);
        Assert.Equal(EntryCompletionCodes.SEND_FAILED, Assert.IsType<EmailSendResult>(failed.Value).Code);
    }

    [Fact]
    public async Task ResendConfirmation_ShouldAnswer401_WhenUserDoesNotExist()
    {
        var result = await _f.Controller(999).ResendConfirmation();

        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task ForgotPassword_ShouldAnswerTheSame_ForExistingUnknownAndFailingEmails()
    {
        _f.AddUser("ana@example.com");
        var controller = _f.Controller();

        var existing = Snapshot(await controller.ForgotPassword(new ForgotPasswordInfo { Email = "ana@example.com" }));
        var unknown = Snapshot(await controller.ForgotPassword(new ForgotPasswordInfo { Email = "ninguem@example.com" }));
        _f.FailWhen = _ => true;
        var failing = Snapshot(await controller.ForgotPassword(new ForgotPasswordInfo { Email = "ana@example.com" }));

        Assert.Equal(200, existing.Status);
        Assert.Equal(existing, unknown);
        Assert.Equal(existing, failing);
        Assert.Single(_f.Sent); // only the existing account received the e-mail
        Assert.Equal(2, _f.Attempts.Count);
    }

    [Fact]
    public async Task ChangePassword_ShouldAnswer204_EvenWhenTheNoticeFails()
    {
        var user = _f.AddUser();
        _f.FailWhen = _ => true;

        var change = await _f.Controller(user.UserId).ChangePassword(new ChangePasswordInfo
        {
            CurrentPassword = AuthEmailFixture.Password,
            NewPassword = AuthEmailFixture.NewPassword
        });

        Assert.IsType<NoContentResult>(change);
    }
}
