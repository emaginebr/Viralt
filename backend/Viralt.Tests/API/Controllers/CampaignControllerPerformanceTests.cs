using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Viralt.API.Controllers;
using Viralt.Domain.Interfaces.Services;
using Viralt.DTO.Campaign;
using Viralt.DTO.Domain;

namespace Viralt.Tests.API.Controllers;

/// <summary>
/// T011 (feature 015, contracts/api-performance.md) — <c>GET api/Campaign/performance/{campaignId}</c>:
/// 200 with <see cref="CampaignPerformanceInfo"/> for the owner (user from the <c>sub</c> claim, never from
/// the request) and 404 <c>{ sucesso: false, mensagem: "Campanha não encontrada." }</c> otherwise.
/// </summary>
public class CampaignControllerPerformanceTests
{
    private const long UserId = 42;
    private const long CampaignId = 12;

    private readonly Mock<ICampaignPerformanceService> _performance = new();

    private CampaignController CreateSut()
    {
        var identity = new ClaimsIdentity(new[] { new Claim("sub", UserId.ToString()) }, "Test");
        return new CampaignController(new Mock<ICampaignService>().Object, new Mock<IWinnerService>().Object, _performance.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
            }
        };
    }

    [Fact]
    public void Performance_ShouldReturn200WithThePerformance_ForTheOwner()
    {
        var info = new CampaignPerformanceInfo
        {
            CampaignId = CampaignId, Timezone = "America/Sao_Paulo", From = "2027-01-11", To = "2027-01-11",
            TotalParticipants = 3,
            Daily = new List<DailyRegistrationInfo> { new() { Date = "2027-01-11", Registrations = 3 } }
        };
        _performance.Setup(s => s.Get(CampaignId, UserId)).Returns(info);

        var result = CreateSut().Performance(CampaignId);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Same(info, ok.Value);
        _performance.Verify(s => s.Get(CampaignId, UserId), Times.Once);
    }

    [Fact]
    public void Performance_ShouldReturn404_WhenTheCampaignIsMissingOrOfAnotherOwner()
    {
        _performance.Setup(s => s.Get(It.IsAny<long>(), It.IsAny<long>())).Returns((CampaignPerformanceInfo)null);

        var result = CreateSut().Performance(CampaignId);

        var notFound = Assert.IsType<NotFoundObjectResult>(result);
        var body = Assert.IsType<StatusResult>(notFound.Value);
        Assert.False(body.Sucesso);
        Assert.Equal("Campanha não encontrada.", body.Mensagem);
        Assert.Equal(CampaignController.MSG_CAMPAIGN_NOT_FOUND, body.Mensagem);
    }
}
