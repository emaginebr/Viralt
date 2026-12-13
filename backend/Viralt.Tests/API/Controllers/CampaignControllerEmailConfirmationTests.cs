using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Viralt.API.Controllers;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.Domain.Validators;
using Viralt.DTO.Campaign;
using Viralt.DTO.Domain;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;

using Viralt.Tests.Helpers;

namespace Viralt.Tests.API.Controllers;

/// <summary>
/// <c>POST api/Campaign/insert</c> and <c>POST api/Campaign/duplicate/{id}</c> answer 403
/// <c>{ sucesso: false, mensagem, erros: [], code: "EMAIL_NOT_CONFIRMED" }</c> while the organizer of the
/// token (JWT or personal access token: same <c>sub</c> claim) has not confirmed the e-mail.
/// </summary>
public class CampaignControllerEmailConfirmationTests
{
    private const long UserId = 42;
    private const long CampaignId = 100;

    private readonly Mock<ICampaignRepository<Campaign>> _campaignRepo = new();
    private readonly Mock<IUserRepository<User>> _userRepo = new();

    public CampaignControllerEmailConfirmationTests()
    {
        _campaignRepo.Setup(r => r.Insert(It.IsAny<Campaign>())).Returns<Campaign>(c => c);
        _campaignRepo.Setup(r => r.GetById(CampaignId))
            .Returns(() => new Campaign { CampaignId = CampaignId, UserId = UserId, Title = "Campanha", Slug = "campanha", BrandId = BrandId });
    }

    private const long BrandId = 9;

    private CampaignController CreateSut(DateTime? emailConfirmedAt)
    {
        _userRepo.Setup(r => r.GetByIdAsync(UserId))
            .ReturnsAsync(new User { UserId = UserId, Email = "ana@viralt.local", EmailConfirmedAt = emailConfirmedAt });
        var entryRepo = new Mock<ICampaignEntryRepository<CampaignEntry>>();
        entryRepo.Setup(r => r.ListEntries(It.IsAny<long>())).Returns(new List<CampaignEntry>());
        // Feature 014: every new campaign belongs to a brand of its owner.
        var brandRepo = new Mock<IBrandRepository<Brand>>();
        brandRepo.Setup(r => r.GetById(BrandId)).Returns(new Brand { BrandId = BrandId, UserId = UserId, Name = "Marca" });
        var service = new CampaignService(_campaignRepo.Object, brandRepo.Object, entryRepo.Object,
            _userRepo.Object, new Mock<IImageAppService>().Object, new Mock<ICampaignImageCleanupService>().Object, new CampaignValidator(), TestPlans.Unlimited());
        var identity = new ClaimsIdentity(new[] { new Claim("sub", UserId.ToString()) }, "Test");
        return new CampaignController(service, new Mock<IWinnerService>().Object, new Mock<ICampaignPerformanceService>().Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
            }
        };
    }

    private static void AssertEmailNotConfirmed(IActionResult result)
    {
        var forbidden = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status403Forbidden, forbidden.StatusCode);
        var body = Assert.IsType<CodedStatusResult>(forbidden.Value);
        Assert.False(body.Sucesso);
        Assert.Equal("EMAIL_NOT_CONFIRMED", body.Code);
        Assert.Equal("Confirme seu e-mail para criar campanhas.", body.Mensagem);
        Assert.Empty(body.Erros);

        var json = JsonSerializer.Serialize(body, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Equal("""{"code":"EMAIL_NOT_CONFIRMED","sucesso":false,"mensagem":"Confirme seu e-mail para criar campanhas.","erros":[]}""", json);
    }

    [Fact]
    public void Insert_ShouldReturn403EmailNotConfirmed_WhenEmailIsNotConfirmed()
    {
        AssertEmailNotConfirmed(CreateSut(emailConfirmedAt: null).Insert(new CampaignInfo { Title = "Nova" }));
        _campaignRepo.Verify(r => r.Insert(It.IsAny<Campaign>()), Times.Never);
    }

    [Fact]
    public void Duplicate_ShouldReturn403EmailNotConfirmed_WhenEmailIsNotConfirmed()
    {
        AssertEmailNotConfirmed(CreateSut(emailConfirmedAt: null).Duplicate(CampaignId));
        _campaignRepo.Verify(r => r.Insert(It.IsAny<Campaign>()), Times.Never);
    }

    [Fact]
    public void InsertAndDuplicate_ShouldReturnOk_WhenEmailIsConfirmed()
    {
        var sut = CreateSut(emailConfirmedAt: new DateTime(2026, 12, 1));

        Assert.IsType<OkObjectResult>(sut.Insert(new CampaignInfo { Title = "Nova", BrandId = BrandId }));
        Assert.IsType<OkObjectResult>(sut.Duplicate(CampaignId));
        _campaignRepo.Verify(r => r.Insert(It.IsAny<Campaign>()), Times.Exactly(2));
    }
}
