using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Viralt.API.Controllers;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.DTO.Access;
using Viralt.DTO.Campaign;
using Viralt.DTO.Domain;

namespace Viralt.Tests.API.Controllers;

/// <summary>
/// T007/T009 (feature 020, contracts/api-campaign-end.md) — <c>POST api/Campaign/end/{id}</c>: 200 with the
/// updated <see cref="CampaignInfo"/> (user from the <c>sub</c> claim), 404, 403 <c>ACCESS_WRITE_REQUIRED</c>,
/// 409 <c>CAMPAIGN_ARCHIVED</c>.
/// </summary>
public class CampaignControllerEndTests
{
    private const long UserId = 42;
    private const long CampaignId = 12;

    private readonly Mock<ICampaignService> _campaigns = new();

    private CampaignController CreateSut()
    {
        var identity = new ClaimsIdentity(new[] { new Claim("sub", UserId.ToString()) }, "Test");
        return new CampaignController(_campaigns.Object, new Mock<IWinnerService>().Object, new Mock<ICampaignPerformanceService>().Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
            }
        };
    }

    [Fact]
    public void End_ShouldReturn200WithTheUpdatedCampaign()
    {
        _campaigns.Setup(s => s.End(CampaignId, UserId)).Returns(new CampaignInfo { CampaignId = CampaignId, Status = 3 });

        var ok = Assert.IsType<OkObjectResult>(CreateSut().End(CampaignId));

        Assert.Equal(3, Assert.IsType<CampaignInfo>(ok.Value).Status);
        _campaigns.Verify(s => s.End(CampaignId, UserId), Times.Once);
    }

    [Fact]
    public void End_ShouldReturn404_WithoutAccess()
    {
        _campaigns.Setup(s => s.End(CampaignId, UserId)).Throws(new NotFoundException("Campanha não encontrada"));

        var result = Assert.IsType<NotFoundObjectResult>(CreateSut().End(CampaignId));

        Assert.False(Assert.IsAssignableFrom<StatusResult>(result.Value).Sucesso);
    }

    [Fact]
    public void End_ShouldReturn403AccessWriteRequired_ForAReader()
    {
        _campaigns.Setup(s => s.End(CampaignId, UserId)).Throws(new ForbiddenException("Sem permissão", AccessCodes.ACCESS_WRITE_REQUIRED));

        var result = Assert.IsType<ObjectResult>(CreateSut().End(CampaignId));

        Assert.Equal(StatusCodes.Status403Forbidden, result.StatusCode);
        Assert.Equal(AccessCodes.ACCESS_WRITE_REQUIRED, Assert.IsType<CodedStatusResult>(result.Value).Code);
    }

    [Fact]
    public void End_ShouldReturn409CampaignArchived_WhenArchived()
    {
        _campaigns.Setup(s => s.End(CampaignId, UserId)).Throws(new ConflictException("Arquivada", CampaignCodes.CAMPAIGN_ARCHIVED));

        var result = Assert.IsType<ConflictObjectResult>(CreateSut().End(CampaignId));

        Assert.Equal(CampaignCodes.CAMPAIGN_ARCHIVED, Assert.IsType<CodedStatusResult>(result.Value).Code);
    }
}
