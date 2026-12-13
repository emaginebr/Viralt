using Moq;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.Domain.Validators;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;

using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// Creating a campaign (insert and duplicate) requires a confirmed account e-mail, read from the
/// database on every call (403 <c>EMAIL_NOT_CONFIRMED</c>). Editing and deleting stay allowed.
/// </summary>
public class CampaignEmailConfirmationTests
{
    private const long Owner = 1;
    private const long CampaignId = 100;
    private const long BrandId = 9;

    private readonly Mock<ICampaignRepository<Campaign>> _campaignRepo = new();
    private readonly Mock<IBrandRepository<Brand>> _brandRepo = new();
    private readonly Mock<ICampaignEntryRepository<CampaignEntry>> _entryRepo = new();
    private readonly Mock<IUserRepository<User>> _userRepo = new();
    private readonly CampaignService _sut;

    public CampaignEmailConfirmationTests()
    {
        _campaignRepo.Setup(r => r.Insert(It.IsAny<Campaign>())).Returns<Campaign>(c => c);
        _campaignRepo.Setup(r => r.Update(It.IsAny<Campaign>())).Returns<Campaign>(c => c);
        _campaignRepo.Setup(r => r.GetById(CampaignId))
            .Returns(() => new Campaign { CampaignId = CampaignId, UserId = Owner, Title = "Campanha", Slug = "campanha", BrandId = BrandId });
        // Feature 014: every new campaign belongs to a brand of its owner.
        _brandRepo.Setup(r => r.GetById(BrandId)).Returns(new Brand { BrandId = BrandId, UserId = Owner, Name = "Marca" });
        _entryRepo.Setup(r => r.ListEntries(It.IsAny<long>())).Returns(new List<CampaignEntry>());
        _sut = new CampaignService(_campaignRepo.Object, _brandRepo.Object, _entryRepo.Object, _userRepo.Object,
            new Mock<IImageAppService>().Object, new Mock<ICampaignImageCleanupService>().Object, new CampaignValidator(), TestPlans.Unlimited());
    }

    private void GivenUser(DateTime? emailConfirmedAt) =>
        _userRepo.Setup(r => r.GetByIdAsync(Owner))
            .ReturnsAsync(new User { UserId = Owner, Email = "ana@viralt.local", EmailConfirmedAt = emailConfirmedAt });

    private static CampaignInfo NewDto() => new() { Title = "Nova campanha", BrandId = BrandId };

    [Fact]
    public void Insert_ShouldThrowForbiddenWithCode_WhenEmailIsNotConfirmed()
    {
        GivenUser(emailConfirmedAt: null);

        var ex = Assert.Throws<ForbiddenException>(() => _sut.Insert(NewDto(), Owner));

        Assert.Equal(CampaignCodes.EMAIL_NOT_CONFIRMED, ex.Code);
        Assert.Equal("EMAIL_NOT_CONFIRMED", ex.Code);
        Assert.Equal("Confirme seu e-mail para criar campanhas.", ex.Message);
        _campaignRepo.Verify(r => r.Insert(It.IsAny<Campaign>()), Times.Never);
    }

    [Fact]
    public void Insert_ShouldThrowForbidden_WhenUserDoesNotExist()
    {
        _userRepo.Setup(r => r.GetByIdAsync(Owner)).ReturnsAsync((User)null);

        var ex = Assert.Throws<ForbiddenException>(() => _sut.Insert(NewDto(), Owner));

        Assert.Equal(CampaignCodes.EMAIL_NOT_CONFIRMED, ex.Code);
        _campaignRepo.Verify(r => r.Insert(It.IsAny<Campaign>()), Times.Never);
    }

    [Fact]
    public void Insert_ShouldCreateCampaign_WhenEmailIsConfirmed()
    {
        GivenUser(emailConfirmedAt: new DateTime(2026, 12, 1));

        var created = _sut.Insert(NewDto(), Owner);

        Assert.Equal("Nova campanha", created.Title);
        _campaignRepo.Verify(r => r.Insert(It.Is<Campaign>(c => c.UserId == Owner)), Times.Once);
    }

    [Fact]
    public void Insert_ShouldReadTheDatabaseOnEveryCall_SoAConfirmationAfterLoginIsAccepted()
    {
        GivenUser(emailConfirmedAt: null);
        Assert.Throws<ForbiddenException>(() => _sut.Insert(NewDto(), Owner));

        GivenUser(emailConfirmedAt: new DateTime(2026, 12, 1));
        _sut.Insert(NewDto(), Owner);

        _userRepo.Verify(r => r.GetByIdAsync(Owner), Times.Exactly(2));
        _campaignRepo.Verify(r => r.Insert(It.IsAny<Campaign>()), Times.Once);
    }

    [Fact]
    public void Duplicate_ShouldThrowForbiddenWithCode_WhenEmailIsNotConfirmed()
    {
        GivenUser(emailConfirmedAt: null);

        var ex = Assert.Throws<ForbiddenException>(() => _sut.Duplicate(CampaignId, Owner));

        Assert.Equal(CampaignCodes.EMAIL_NOT_CONFIRMED, ex.Code);
        _campaignRepo.Verify(r => r.Insert(It.IsAny<Campaign>()), Times.Never);
    }

    [Fact]
    public void Duplicate_ShouldCreateCopy_WhenEmailIsConfirmed()
    {
        GivenUser(emailConfirmedAt: new DateTime(2026, 12, 1));

        var copy = _sut.Duplicate(CampaignId, Owner);

        Assert.Equal("Campanha (Copy)", copy.Title);
        Assert.False(copy.IsPublished);
        _campaignRepo.Verify(r => r.Insert(It.Is<Campaign>(c => c.UserId == Owner)), Times.Once);
    }

    [Fact]
    public void UpdateAndDelete_ShouldStayAllowed_WhenEmailIsNotConfirmed()
    {
        GivenUser(emailConfirmedAt: null);

        _sut.Update(new CampaignInfo { CampaignId = CampaignId, Title = "Editada", Slug = "campanha" }, Owner);
        _sut.Delete(CampaignId, Owner);

        _campaignRepo.Verify(r => r.Update(It.IsAny<Campaign>()), Times.Once);
        _campaignRepo.Verify(r => r.Delete(CampaignId), Times.Once);
        _userRepo.Verify(r => r.GetByIdAsync(It.IsAny<long>()), Times.Never);
    }
}
