using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Viralt.API.Controllers;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Services;
using Viralt.DTO.Campaign;
using Viralt.DTO.Domain;

namespace Viralt.Tests.API.Controllers;

/// <summary>
/// T036 (feature 008, US3) — <c>GET api/Client/answers/{campaignId}</c>: 200 with the owner's answers,
/// 404 for a campaign of another organizer (service returns null), the user always taken from the
/// <c>sub</c> claim, and 401 without it.
/// </summary>
public class ClientControllerAnswersTests
{
    private const long UserId = 42;
    private const long CampaignId = 100;

    private readonly Mock<IEntryAnswerService> _answerService = new();
    private readonly Mock<IClientService> _clientService = new();

    private ClientController CreateSut(long? userId = UserId)
    {
        var identity = userId.HasValue
            ? new ClaimsIdentity(new[] { new Claim("sub", userId.Value.ToString()) }, "Test")
            : new ClaimsIdentity();
        return new ClientController(_clientService.Object, _answerService.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
            }
        };
    }

    [Fact]
    public async Task Answers_ShouldReturnOkWithAnswers_WhenUserOwnsCampaign()
    {
        var expected = new List<EntryAnswerInfo>
        {
            new() { ClientId = 7, EntryId = 45, EntryType = 7, EntryTitle = "Qual seu sabor favorito?", Value = "Morango", CompletedAt = new DateTime(2026, 12, 6, 15, 0, 0) }
        };
        _answerService.Setup(s => s.GetAnswersAsync(CampaignId, UserId)).ReturnsAsync(expected);

        var result = await CreateSut().Answers(CampaignId);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Same(expected, ok.Value);
    }

    [Fact]
    public async Task Answers_ShouldReturnOkWithEmptyList_WhenCampaignHasNoAnswers()
    {
        _answerService.Setup(s => s.GetAnswersAsync(CampaignId, UserId)).ReturnsAsync(new List<EntryAnswerInfo>());

        var ok = Assert.IsType<OkObjectResult>(await CreateSut().Answers(CampaignId));

        Assert.Empty(Assert.IsAssignableFrom<IEnumerable<EntryAnswerInfo>>(ok.Value));
    }

    [Fact]
    public async Task Answers_ShouldReturnNotFound_WhenCampaignBelongsToAnotherOwner()
    {
        _answerService.Setup(s => s.GetAnswersAsync(CampaignId, UserId)).ReturnsAsync((List<EntryAnswerInfo>)null);

        var result = await CreateSut().Answers(CampaignId);

        var notFound = Assert.IsType<NotFoundObjectResult>(result);
        var status = Assert.IsType<StatusResult>(notFound.Value);
        Assert.False(status.Sucesso);
        Assert.Equal(CampaignOwnership.CAMPAIGN_NOT_FOUND, status.Mensagem);
    }

    [Fact]
    public async Task Answers_ShouldUseUserFromClaim()
    {
        _answerService.Setup(s => s.GetAnswersAsync(It.IsAny<long>(), It.IsAny<long>())).ReturnsAsync(new List<EntryAnswerInfo>());

        await CreateSut(userId: 77).Answers(CampaignId);

        _answerService.Verify(s => s.GetAnswersAsync(CampaignId, 77), Times.Once);
    }

    [Fact]
    public async Task Answers_ShouldReturnUnauthorized_WhenSubClaimIsMissing()
    {
        var result = await CreateSut(userId: null).Answers(CampaignId);

        var objectResult = Assert.IsAssignableFrom<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status401Unauthorized, objectResult.StatusCode);
        _answerService.Verify(s => s.GetAnswersAsync(It.IsAny<long>(), It.IsAny<long>()), Times.Never);
    }

    [Fact]
    public void Controller_ShouldRequireAuthorization()
    {
        Assert.NotNull(typeof(ClientController).GetCustomAttributes(typeof(AuthorizeAttribute), true).SingleOrDefault());
        var method = typeof(ClientController).GetMethod(nameof(ClientController.Answers))!;
        var get = Assert.Single(method.GetCustomAttributes(typeof(HttpGetAttribute), true).Cast<HttpGetAttribute>());
        Assert.Equal("answers/{campaignId}", get.Template);
    }
}
