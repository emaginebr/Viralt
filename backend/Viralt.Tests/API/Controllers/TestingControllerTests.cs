using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Moq;
using Viralt.API.Auth;
using Viralt.API.Controllers;
using Viralt.Application;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.DTO.Domain;
using Viralt.DTO.Settings;
using Viralt.DTO.Testing;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.API.Controllers;

/// <summary>
/// T004/T006 (feature 020, contracts/api-environment-testing.md) — <c>POST api/testing/confirm-email</c>:
/// 404 <b>without body</b> in production, without configured key, without or with a wrong
/// <c>X-Viralt-Test-Key</c> (the service is never called); 400 <c>TEST_EMAIL_DOMAIN</c>; 404
/// <c>USER_NOT_FOUND</c>; 200 <c>{ sucesso: true, emailConfirmed: true }</c>. The key is never logged.
/// </summary>
public class TestingControllerTests
{
    private const string Key = "test-key-0123456789";
    private const string Email = "owner-1@e2e.viralt.test";

    private readonly Mock<IAuthService> _auth = new();
    private readonly ListLogger<TestingController> _logger = new();

    private TestingController CreateSut(string stage = "Homologation", string apiKey = Key, string header = Key)
    {
        var context = new DefaultHttpContext();
        if (header != null)
            context.Request.Headers[TestingController.TEST_KEY_HEADER] = header;
        return new TestingController(_auth.Object,
            Options.Create(new DeploymentSettings { Stage = stage }),
            Options.Create(new TestingSettings { ApiKey = apiKey }),
            _logger)
        {
            ControllerContext = new ControllerContext { HttpContext = context }
        };
    }

    private static TestingConfirmEmailRequest Body(string email = Email) => new() { Email = email };

    private void AssertHiddenNotFound(IActionResult result)
    {
        Assert.IsType<NotFoundResult>(result);
        _auth.Verify(a => a.ConfirmEmailForTestingAsync(It.IsAny<string>()), Times.Never);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData(null)]
    [InlineData("invalid")]
    public async Task ConfirmEmail_ShouldAnswer404WithoutBody_InProduction(string stage) =>
        AssertHiddenNotFound(await CreateSut(stage: stage).ConfirmEmail(Body()));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task ConfirmEmail_ShouldAnswer404WithoutBody_WithoutConfiguredKey(string apiKey) =>
        AssertHiddenNotFound(await CreateSut(apiKey: apiKey, header: apiKey).ConfirmEmail(Body()));

    [Fact]
    public async Task ConfirmEmail_ShouldAnswer404WithoutBody_WithoutHeader() =>
        AssertHiddenNotFound(await CreateSut(header: null).ConfirmEmail(Body()));

    [Theory]
    [InlineData("wrong")]
    [InlineData(Key + "x")]
    [InlineData("TEST-KEY-0123456789")]
    public async Task ConfirmEmail_ShouldAnswer404WithoutBody_WithWrongKey(string header) =>
        AssertHiddenNotFound(await CreateSut(header: header).ConfirmEmail(Body()));

    [Fact]
    public async Task ConfirmEmail_ShouldAnswer404WithoutBody_WithoutRequestBodyAndWithoutKey() =>
        AssertHiddenNotFound(await CreateSut(header: null).ConfirmEmail(null));

    [Fact]
    public async Task ConfirmEmail_ShouldNeverLogTheKey()
    {
        await CreateSut(header: "wrong-secret-value").ConfirmEmail(Body());
        await CreateSut().ConfirmEmail(Body());

        Assert.DoesNotContain("wrong-secret-value", _logger.AllText);
        Assert.DoesNotContain(Key, _logger.AllText);
    }

    [Theory]
    [InlineData("Homologation")]
    [InlineData("Development")]
    public async Task ConfirmEmail_ShouldAnswer200_WithTheRightKeyOutsideProduction(string stage)
    {
        var result = await CreateSut(stage: stage).ConfirmEmail(Body());

        var ok = Assert.IsType<OkObjectResult>(result);
        var body = Assert.IsType<TestingConfirmEmailResult>(ok.Value);
        Assert.True(body.Sucesso);
        Assert.True(body.EmailConfirmed);
        _auth.Verify(a => a.ConfirmEmailForTestingAsync(Email), Times.Once);
    }

    [Fact]
    public async Task ConfirmEmail_ShouldAnswer400TestEmailDomain_OutsideTheTestDomain()
    {
        _auth.Setup(a => a.ConfirmEmailForTestingAsync("ana@gmail.com"))
            .ThrowsAsync(new DomainValidationException("fora", new[] { "fora" }, TestingCodes.TEST_EMAIL_DOMAIN));

        var result = await CreateSut().ConfirmEmail(Body("ana@gmail.com"));

        var bad = Assert.IsType<BadRequestObjectResult>(result);
        var body = Assert.IsType<CodedStatusResult>(bad.Value);
        Assert.False(body.Sucesso);
        Assert.Equal("TEST_EMAIL_DOMAIN", body.Code);
    }

    [Fact]
    public async Task ConfirmEmail_ShouldAnswer404UserNotFound_WithoutAccount()
    {
        _auth.Setup(a => a.ConfirmEmailForTestingAsync(Email))
            .ThrowsAsync(new NotFoundException("Conta não encontrada", TestingCodes.USER_NOT_FOUND));

        var result = await CreateSut().ConfirmEmail(Body());

        var notFound = Assert.IsType<NotFoundObjectResult>(result);
        Assert.Equal("USER_NOT_FOUND", Assert.IsType<CodedStatusResult>(notFound.Value).Code);
    }

    [Fact]
    public void Endpoint_ShouldBeAnonymousRateLimitedAndWithoutApiController()
    {
        var type = typeof(TestingController);
        var action = type.GetMethod(nameof(TestingController.ConfirmEmail))!;

        Assert.NotEmpty(type.GetCustomAttributes(typeof(AllowAnonymousAttribute), true));
        Assert.Empty(type.GetCustomAttributes(typeof(ApiControllerAttribute), true));
        Assert.NotEmpty(action.GetCustomAttributes(typeof(EmailRateLimitAttribute), true));
        Assert.NotEmpty(action.GetCustomAttributes(typeof(AllowUnconfirmedEmailAttribute), true));
    }

    [Theory]
    [InlineData("abc", "abc", true)]
    [InlineData("abc", "abd", false)]
    [InlineData("abc", "abcd", false)]
    [InlineData("abc", null, false)]
    public void KeysMatch_ShouldCompareExactly(string expected, string provided, bool match) =>
        Assert.Equal(match, TestingController.KeysMatch(expected, provided));
}
