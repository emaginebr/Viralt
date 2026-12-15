using Moq;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.Domain.Validators;
using Viralt.DTO.Access;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T007/T009 (feature 020, contracts/api-campaign-end.md) — <see cref="CampaignService.End"/>: Write access
/// through <see cref="IAccessService"/> (no access → 404, reader → 403 <c>ACCESS_WRITE_REQUIRED</c>),
/// archived → 409 <c>CAMPAIGN_ARCHIVED</c>, otherwise status 3 (idempotent) without touching the end
/// time, the publication or the winners.
/// </summary>
public class CampaignEndTests
{
    private const long Owner = 42;
    private const long CampaignId = 12;
    private static readonly DateTime EndTime = new(2026, 12, 31, 23, 59, 0);

    private readonly Mock<ICampaignRepository<Campaign>> _campaignRepo = new();
    private readonly Mock<IBrandRepository<Brand>> _brandRepo = new();
    private readonly Mock<IAccessService> _access = OwnOnlyAccessService.Mock();

    public CampaignEndTests()
    {
        _campaignRepo.Setup(r => r.Update(It.IsAny<Campaign>())).Returns((Campaign c) => c);
    }

    private CampaignService CreateSut(IAccessService access = null) =>
        new(_campaignRepo.Object, _brandRepo.Object, new Mock<ICampaignEntryRepository<CampaignEntry>>().Object,
            ConfirmedUserRepository.Create(), new Mock<IImageAppService>().Object,
            new Mock<ICampaignImageCleanupService>().Object, new CampaignValidator(), TestPlans.Unlimited(),
            access ?? _access.Object);

    private Campaign ArrangeCampaign(int status)
    {
        var campaign = new Campaign
        {
            CampaignId = CampaignId, UserId = Owner, Title = "Sorteio", Slug = "sorteio",
            Status = status, IsPublished = true, EndTime = EndTime
        };
        _access.Setup(a => a.RequireCampaign(CampaignId, Owner, AccessLevel.Write)).Returns(campaign);
        _campaignRepo.Setup(r => r.GetById(CampaignId)).Returns(campaign);
        return campaign;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    public void End_ShouldSetStatusEnded_KeepingEndTimeAndPublication(int status)
    {
        var campaign = ArrangeCampaign(status);

        var info = CreateSut().End(CampaignId, Owner);

        Assert.Equal(3, info.Status);
        Assert.Equal(CampaignId, info.CampaignId);
        Assert.True(info.IsPublished);
        Assert.Equal(EndTime, info.EndTime);
        _campaignRepo.Verify(r => r.Update(It.Is<Campaign>(c => c.Status == 3 && c.IsPublished && c.EndTime == EndTime)), Times.Once);
        _access.Verify(a => a.RequireCampaign(CampaignId, Owner, AccessLevel.Write), Times.Once);
        Assert.Equal(3, campaign.Status);
    }

    [Fact]
    public void End_ShouldBeIdempotent_WhenAlreadyEnded()
    {
        ArrangeCampaign(3);

        var first = CreateSut().End(CampaignId, Owner);
        var second = CreateSut().End(CampaignId, Owner);

        Assert.Equal(3, first.Status);
        Assert.Equal(3, second.Status);
        _campaignRepo.Verify(r => r.Update(It.IsAny<Campaign>()), Times.Never);
    }

    [Fact]
    public void End_ShouldThrowCampaignArchived_WhenArchived()
    {
        ArrangeCampaign(5);

        var ex = Assert.Throws<ConflictException>(() => CreateSut().End(CampaignId, Owner));

        Assert.Equal(CampaignCodes.CAMPAIGN_ARCHIVED, ex.Code);
        _campaignRepo.Verify(r => r.Update(It.IsAny<Campaign>()), Times.Never);
    }

    [Fact]
    public void End_ShouldThrowAccessWriteRequired_ForATeamReader()
    {
        _access.Setup(a => a.RequireCampaign(CampaignId, Owner, AccessLevel.Write))
            .Throws(new ForbiddenException("Sem permissão", AccessCodes.ACCESS_WRITE_REQUIRED));

        var ex = Assert.Throws<ForbiddenException>(() => CreateSut().End(CampaignId, Owner));

        Assert.Equal(AccessCodes.ACCESS_WRITE_REQUIRED, ex.Code);
        _campaignRepo.Verify(r => r.Update(It.IsAny<Campaign>()), Times.Never);
    }

    [Fact]
    public void End_ShouldThrowNotFound_ForACampaignOfAnotherOwner()
    {
        // Real owner-only access check: the campaign exists but belongs to someone else.
        _campaignRepo.Setup(r => r.GetById(CampaignId)).Returns(new Campaign { CampaignId = CampaignId, UserId = 999, Status = 1 });
        var sut = CreateSut(AccessService.OwnerOnly(_campaignRepo.Object, _brandRepo.Object));

        Assert.Throws<NotFoundException>(() => sut.End(CampaignId, Owner));
        _campaignRepo.Verify(r => r.Update(It.IsAny<Campaign>()), Times.Never);
    }

    [Fact]
    public void End_ShouldThrowNotFound_ForAMissingCampaign()
    {
        var sut = CreateSut(AccessService.OwnerOnly(_campaignRepo.Object, _brandRepo.Object));

        Assert.Throws<NotFoundException>(() => sut.End(404, Owner));
    }
}
