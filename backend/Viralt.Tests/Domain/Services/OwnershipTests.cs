using Viralt.Tests.Helpers;
using Moq;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.Domain.Validators;
using Viralt.DTO.Access;
using Viralt.DTO.Campaign;
using Viralt.DTO.Client;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Domain.Interfaces.Services;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// SC-005: organizer B never reaches campaign data of organizer A. Every operation answers with
/// <see cref="NotFoundException"/> (HTTP 404) and nothing is written.
/// </summary>
public class OwnershipTests
{
    private const long OwnerA = 1;
    private const long OwnerB = 2;
    private const long CampaignOfA = 100;
    private const long CampaignOfB = 200;
    private const long MissingCampaign = 999;

    private const long EntryOfA = 1000;
    private const long EntryOfB = 2000;
    private const long FieldOfA = 1100;
    private const long FieldOfB = 2100;
    private const long PrizeOfA = 1200;
    private const long PrizeOfB = 2200;
    private const long WinnerOfA = 1300;
    private const long ClientOfA = 1400;
    private const long SubmissionOfA = 1500;
    private const long BrandOfA = 1600;

    private readonly Mock<ICampaignRepository<Campaign>> _campaignRepo = new();
    private readonly Mock<IBrandRepository<Brand>> _brandRepo = new();
    private readonly Mock<ICampaignEntryRepository<CampaignEntry>> _entryRepo = new();
    private readonly Mock<ICampaignFieldRepository<CampaignField>> _fieldRepo = new();
    private readonly Mock<IPrizeRepository<Prize>> _prizeRepo = new();
    private readonly Mock<IWinnerRepository<Winner>> _winnerRepo = new();
    private readonly Mock<IClientRepository<Client>> _clientRepo = new();
    private readonly Mock<ISubmissionRepository<Submission>> _submissionRepo = new();
    private readonly Mock<IVoteRepository<Vote>> _voteRepo = new();
    private readonly Mock<IMailerSendAppService> _mailer = new();

    public OwnershipTests()
    {
        _campaignRepo.Setup(r => r.GetById(CampaignOfA)).Returns(new Campaign { CampaignId = CampaignOfA, UserId = OwnerA, Title = "A" });
        _campaignRepo.Setup(r => r.GetById(CampaignOfB)).Returns(new Campaign { CampaignId = CampaignOfB, UserId = OwnerB, Title = "B" });
        _campaignRepo.Setup(r => r.GetById(MissingCampaign)).Returns((Campaign)null);

        _brandRepo.Setup(r => r.GetById(BrandOfA)).Returns(new Brand { BrandId = BrandOfA, UserId = OwnerA });

        _entryRepo.Setup(r => r.GetById(EntryOfA)).Returns(new CampaignEntry { EntryId = EntryOfA, CampaignId = CampaignOfA });
        _entryRepo.Setup(r => r.GetById(EntryOfB)).Returns(new CampaignEntry { EntryId = EntryOfB, CampaignId = CampaignOfB });
        _fieldRepo.Setup(r => r.GetById(FieldOfA)).Returns(new CampaignField { FieldId = FieldOfA, CampaignId = CampaignOfA });
        _fieldRepo.Setup(r => r.GetById(FieldOfB)).Returns(new CampaignField { FieldId = FieldOfB, CampaignId = CampaignOfB });
        _prizeRepo.Setup(r => r.GetById(PrizeOfA)).Returns(new Prize { PrizeId = PrizeOfA, CampaignId = CampaignOfA });
        _prizeRepo.Setup(r => r.GetById(PrizeOfB)).Returns(new Prize { PrizeId = PrizeOfB, CampaignId = CampaignOfB });
        _winnerRepo.Setup(r => r.GetById(WinnerOfA)).Returns(new Winner { WinnerId = WinnerOfA, CampaignId = CampaignOfA, ClientId = ClientOfA });
        _clientRepo.Setup(r => r.GetById(ClientOfA)).Returns(new Client { ClientId = ClientOfA, CampaignId = CampaignOfA, Email = "a@example.com" });
        _clientRepo.Setup(r => r.ListClients(CampaignOfA)).Returns(new List<Client> { new() { ClientId = ClientOfA, CampaignId = CampaignOfA } });
        _submissionRepo.Setup(r => r.GetById(SubmissionOfA)).Returns(new Submission { SubmissionId = SubmissionOfA, CampaignId = CampaignOfA });
    }

    private CampaignService CampaignService() => new(_campaignRepo.Object, _brandRepo.Object, _entryRepo.Object, ConfirmedUserRepository.Create(), new Mock<IImageAppService>().Object, new Mock<ICampaignImageCleanupService>().Object, new CampaignValidator(), TestPlans.Unlimited());
    private CampaignEntryService EntryService() => new(_entryRepo.Object, _campaignRepo.Object, new CampaignEntryValidator(), TestPlans.Unlimited());
    private CampaignFieldService FieldService() => new(_fieldRepo.Object, _campaignRepo.Object);
    private PrizeService PrizeService() => new(_prizeRepo.Object, _campaignRepo.Object, new Mock<IImageAppService>().Object, new Mock<ICampaignImageCleanupService>().Object);
    private WinnerService WinnerService() => new(_winnerRepo.Object, _clientRepo.Object, _campaignRepo.Object, _prizeRepo.Object,
        new EmailNotificationService(new Viralt.Infra.AppServices.EmailTemplateService(), _mailer.Object,
            Microsoft.Extensions.Options.Options.Create(new Viralt.DTO.Settings.FrontendSetting())));
    private ClientService ClientService() => new(_clientRepo.Object, _campaignRepo.Object);
    private SubmissionService SubmissionService() => new(_submissionRepo.Object, _voteRepo.Object, _campaignRepo.Object);

    // ---------- CampaignOwnership (single source of the rule) ----------

    [Fact]
    public void GetCampaign_ShouldReturnCampaign_WhenUserIsTheOwner()
    {
        var campaign = Access().GetCampaign(CampaignOfA, OwnerA, AccessLevel.Write);

        Assert.Equal(CampaignOfA, campaign.CampaignId);
    }

    [Fact]
    public void GetCampaign_ShouldThrowSameNotFound_WhenCampaignIsOfAnotherOwnerOrMissing()
    {
        var foreign = Assert.Throws<NotFoundException>(() => Access().GetCampaign(CampaignOfA, OwnerB, AccessLevel.Read));
        var missing = Assert.Throws<NotFoundException>(() => Access().GetCampaign(MissingCampaign, OwnerB, AccessLevel.Read));

        // Same message: the response does not reveal that the campaign exists
        Assert.Equal(CampaignOwnership.CAMPAIGN_NOT_FOUND, foreign.Message);
        Assert.Equal(missing.Message, foreign.Message);
    }

    [Theory]
    [InlineData(CampaignOfA, OwnerA, true)]
    [InlineData(CampaignOfA, OwnerB, false)]
    [InlineData(MissingCampaign, OwnerA, false)]
    public void GetCampaignRole_ShouldReflectOwnership_WhenCalled(long campaignId, long userId, bool expected)
    {
        var access = Access();
        var role = access.GetCampaignRole(_campaignRepo.Object.GetById(campaignId), userId);
        Assert.Equal(expected, role == BrandRole.Owner);
    }

    private IAccessService Access() => AccessService.OwnerOnly(_campaignRepo.Object);

    // ---------- Campaign ----------

    [Fact]
    public void CampaignGetById_ShouldThrowNotFound_WhenCampaignIsOfAnotherOwner()
    {
        Assert.Throws<NotFoundException>(() => CampaignService().GetById(CampaignOfA, OwnerB));
    }

    [Fact]
    public void CampaignUpdate_ShouldThrowNotFoundAndNotWrite_WhenCampaignIsOfAnotherOwner()
    {
        var dto = new CampaignInfo { CampaignId = CampaignOfA, UserId = OwnerB, Title = "hijack" };

        Assert.Throws<NotFoundException>(() => CampaignService().Update(dto, OwnerB));

        _campaignRepo.Verify(r => r.Update(It.IsAny<Campaign>()), Times.Never);
    }

    [Fact]
    public void CampaignUpdate_ShouldKeepOwnerFromSession_WhenBodyTriesToTransferOwnership()
    {
        _campaignRepo.Setup(r => r.Update(It.IsAny<Campaign>())).Returns<Campaign>(c => c);
        var dto = new CampaignInfo { CampaignId = CampaignOfB, UserId = OwnerA, Title = "B" };

        var result = CampaignService().Update(dto, OwnerB);

        Assert.Equal(OwnerB, result.UserId);
        _campaignRepo.Verify(r => r.Update(It.Is<Campaign>(c => c.UserId == OwnerB)), Times.Once);
    }

    [Fact]
    public void CampaignInsert_ShouldThrowNotFound_WhenBrandIsOfAnotherOwner()
    {
        var dto = new CampaignInfo { Title = "Nova", BrandId = BrandOfA };

        Assert.Throws<NotFoundException>(() => CampaignService().Insert(dto, OwnerB));

        _campaignRepo.Verify(r => r.Insert(It.IsAny<Campaign>()), Times.Never);
    }

    [Fact]
    public void CampaignDelete_ShouldThrowNotFoundAndNotDelete_WhenCampaignIsOfAnotherOwner()
    {
        Assert.Throws<NotFoundException>(() => CampaignService().Delete(CampaignOfA, OwnerB));

        _campaignRepo.Verify(r => r.Delete(It.IsAny<long>()), Times.Never);
    }

    [Fact]
    public void CampaignDuplicate_ShouldThrowNotFoundAndNotInsert_WhenCampaignIsOfAnotherOwner()
    {
        Assert.Throws<NotFoundException>(() => CampaignService().Duplicate(CampaignOfA, OwnerB));

        _campaignRepo.Verify(r => r.Insert(It.IsAny<Campaign>()), Times.Never);
    }

    [Fact]
    public void Draw_ShouldThrowNotFoundAndNotCreateWinners_WhenCampaignIsOfAnotherOwner()
    {
        Assert.Throws<NotFoundException>(() => WinnerService().DrawWinners(CampaignOfA, 1, 2, OwnerB));

        _clientRepo.Verify(r => r.ListClients(It.IsAny<long>()), Times.Never);
        _winnerRepo.Verify(r => r.Insert(It.IsAny<Winner>()), Times.Never);
        _clientRepo.Verify(r => r.Update(It.IsAny<Client>()), Times.Never);
    }

    // ---------- CampaignEntry ----------

    [Fact]
    public void EntryInsert_ShouldThrowNotFound_WhenCampaignIsOfAnotherOwner()
    {
        Assert.Throws<NotFoundException>(() =>
            EntryService().Insert(new CampaignEntryDefinitionInfo { CampaignId = CampaignOfA }, OwnerB));

        _entryRepo.Verify(r => r.Insert(It.IsAny<CampaignEntry>()), Times.Never);
    }

    [Fact]
    public void EntryUpdate_ShouldThrowNotFound_WhenEntryIsOfAnotherOwner()
    {
        Assert.Throws<NotFoundException>(() =>
            EntryService().Update(new CampaignEntryDefinitionInfo { EntryId = EntryOfA, CampaignId = CampaignOfA }, OwnerB));

        _entryRepo.Verify(r => r.Update(It.IsAny<CampaignEntry>()), Times.Never);
    }

    [Fact]
    public void EntryInsert_ShouldThrowNotFoundBeforeValidation_WhenForeignEntryHasInvalidUnlockAfterPoints()
    {
        // Mandatory + unlockAfterPoints is invalid, but a foreign campaign must answer 404 first.
        Assert.Throws<NotFoundException>(() =>
            EntryService().Insert(new CampaignEntryDefinitionInfo { CampaignId = CampaignOfA, Mandatory = true, UnlockAfterPoints = -1 }, OwnerB));

        _entryRepo.Verify(r => r.Insert(It.IsAny<CampaignEntry>()), Times.Never);
    }

    [Fact]
    public void EntryUpdate_ShouldPersistUnlockAfterPoints_WhenOwnerUpdatesOwnEntry()
    {
        _entryRepo.Setup(r => r.Update(It.IsAny<CampaignEntry>())).Returns<CampaignEntry>(e => e);
        var dto = new CampaignEntryDefinitionInfo
        {
            EntryId = EntryOfA,
            CampaignId = CampaignOfA,
            EntryType = (int)EntryActionType.VisitPage,
            Title = "Visite",
            Entries = 5,
            UnlockAfterPoints = 4,
            TargetUrl = "https://exemplo.com"
        };

        var updated = EntryService().Update(dto, OwnerA);

        Assert.Equal(4, updated.UnlockAfterPoints);
        _entryRepo.Verify(r => r.Update(It.Is<CampaignEntry>(e => e.UnlockAfterPoints == 4)), Times.Once);
    }

    [Fact]
    public void EntryUpdate_ShouldThrowValidation_WhenOwnerSendsMandatoryEntryWithUnlockAfterPoints()
    {
        var dto = new CampaignEntryDefinitionInfo
        {
            EntryId = EntryOfA,
            CampaignId = CampaignOfA,
            EntryType = (int)EntryActionType.VisitPage,
            Title = "Visite",
            Entries = 1,
            Mandatory = true,
            UnlockAfterPoints = 2,
            TargetUrl = "https://exemplo.com"
        };

        var ex = Assert.Throws<DomainValidationException>(() => EntryService().Update(dto, OwnerA));

        Assert.Equal(CampaignEntryService.INVALID_ENTRY, ex.Message);
        Assert.Contains(CampaignEntryValidator.MANDATORY_WITH_UNLOCK, ex.Errors);
        _entryRepo.Verify(r => r.Update(It.IsAny<CampaignEntry>()), Times.Never);
    }

    [Fact]
    public void EntryUpdate_ShouldThrowNotFound_WhenOwnEntryIsMovedToAnotherOwnersCampaign()
    {
        Assert.Throws<NotFoundException>(() =>
            EntryService().Update(new CampaignEntryDefinitionInfo { EntryId = EntryOfB, CampaignId = CampaignOfA }, OwnerB));

        _entryRepo.Verify(r => r.Update(It.IsAny<CampaignEntry>()), Times.Never);
    }

    [Fact]
    public void EntryDelete_ShouldThrowNotFound_WhenEntryIsOfAnotherOwner()
    {
        Assert.Throws<NotFoundException>(() => EntryService().Delete(EntryOfA, OwnerB));

        _entryRepo.Verify(r => r.Delete(It.IsAny<long>()), Times.Never);
    }

    [Fact]
    public void EntryReorder_ShouldThrowNotFoundAndChangeNothing_WhenAnyEntryIsOfAnotherOwner()
    {
        var items = new[]
        {
            new CampaignEntryReorderInfo { EntryId = EntryOfB, SortOrder = 1 },
            new CampaignEntryReorderInfo { EntryId = EntryOfA, SortOrder = 2 }
        };

        Assert.Throws<NotFoundException>(() => EntryService().Reorder(items, OwnerB));

        // The legitimate item of B is not updated either: the whole request is aborted
        _entryRepo.Verify(r => r.Update(It.IsAny<CampaignEntry>()), Times.Never);
    }

    // ---------- CampaignField ----------

    [Fact]
    public void FieldInsert_ShouldThrowNotFound_WhenCampaignIsOfAnotherOwner()
    {
        Assert.Throws<NotFoundException>(() =>
            FieldService().Insert(new CampaignFieldInfo { CampaignId = CampaignOfA }, OwnerB));

        _fieldRepo.Verify(r => r.Insert(It.IsAny<CampaignField>()), Times.Never);
    }

    [Fact]
    public void FieldUpdate_ShouldThrowNotFound_WhenFieldIsOfAnotherOwner()
    {
        Assert.Throws<NotFoundException>(() =>
            FieldService().Update(new CampaignFieldInfo { FieldId = FieldOfA, CampaignId = CampaignOfA }, OwnerB));

        _fieldRepo.Verify(r => r.Update(It.IsAny<CampaignField>()), Times.Never);
    }

    [Fact]
    public void FieldUpdate_ShouldThrowNotFound_WhenOwnFieldIsMovedToAnotherOwnersCampaign()
    {
        Assert.Throws<NotFoundException>(() =>
            FieldService().Update(new CampaignFieldInfo { FieldId = FieldOfB, CampaignId = CampaignOfA }, OwnerB));

        _fieldRepo.Verify(r => r.Update(It.IsAny<CampaignField>()), Times.Never);
    }

    [Fact]
    public void FieldDelete_ShouldThrowNotFound_WhenFieldIsOfAnotherOwner()
    {
        Assert.Throws<NotFoundException>(() => FieldService().Delete(FieldOfA, OwnerB));

        _fieldRepo.Verify(r => r.Delete(It.IsAny<long>()), Times.Never);
    }

    // CampaignField reorder: there is no such operation (no ICampaignFieldService.Reorder and no
    // endpoint in CampaignFieldController), so there is nothing to isolate. Reported as a gap.

    // ---------- Prize ----------

    [Fact]
    public void PrizeInsert_ShouldThrowNotFound_WhenCampaignIsOfAnotherOwner()
    {
        Assert.Throws<NotFoundException>(() =>
            PrizeService().Insert(new PrizeInsertInfo { CampaignId = CampaignOfA, Title = "x" }, OwnerB));

        _prizeRepo.Verify(r => r.Insert(It.IsAny<Prize>()), Times.Never);
    }

    [Fact]
    public void PrizeUpdate_ShouldThrowNotFound_WhenPrizeIsOfAnotherOwner()
    {
        Assert.Throws<NotFoundException>(() =>
            PrizeService().Update(new PrizeUpdateInfo { PrizeId = PrizeOfA, CampaignId = CampaignOfA }, OwnerB));

        _prizeRepo.Verify(r => r.Update(It.IsAny<Prize>()), Times.Never);
    }

    [Fact]
    public void PrizeUpdate_ShouldThrowNotFound_WhenOwnPrizeIsMovedToAnotherOwnersCampaign()
    {
        Assert.Throws<NotFoundException>(() =>
            PrizeService().Update(new PrizeUpdateInfo { PrizeId = PrizeOfB, CampaignId = CampaignOfA }, OwnerB));

        _prizeRepo.Verify(r => r.Update(It.IsAny<Prize>()), Times.Never);
    }

    [Fact]
    public void PrizeDelete_ShouldThrowNotFound_WhenPrizeIsOfAnotherOwner()
    {
        Assert.Throws<NotFoundException>(() => PrizeService().Delete(PrizeOfA, OwnerB));

        _prizeRepo.Verify(r => r.Delete(It.IsAny<long>()), Times.Never);
    }

    [Fact]
    public void PrizeGetAndList_ShouldThrowNotFound_WhenPrizeIsOfAnotherOwner()
    {
        Assert.Throws<NotFoundException>(() => PrizeService().GetById(PrizeOfA, OwnerB));
        Assert.Throws<NotFoundException>(() => PrizeService().ListByCampaign(CampaignOfA, OwnerB));
    }

    // ---------- Winner ----------

    [Fact]
    public async Task WinnerNotify_ShouldThrowNotFoundAndNotSendMail_WhenWinnerIsOfAnotherOwner()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => WinnerService().NotifyWinnerAsync(WinnerOfA, OwnerB));

        _mailer.Verify(m => m.SendMail(It.IsAny<Viralt.DTO.MailerSend.MailerInfo>()), Times.Never);
        _winnerRepo.Verify(r => r.Update(It.IsAny<Winner>()), Times.Never);
    }

    [Fact]
    public async Task WinnerNotifyAllAndList_ShouldThrowNotFound_WhenCampaignIsOfAnotherOwner()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => WinnerService().NotifyAllAsync(CampaignOfA, OwnerB));
        Assert.Throws<NotFoundException>(() => WinnerService().ListByCampaign(CampaignOfA, OwnerB));

        _mailer.Verify(m => m.SendMail(It.IsAny<Viralt.DTO.MailerSend.MailerInfo>()), Times.Never);
    }

    // ---------- Client ----------

    [Fact]
    public void ClientDisqualify_ShouldThrowNotFoundAndNotWrite_WhenClientIsOfAnotherOwner()
    {
        Assert.Throws<NotFoundException>(() => ClientService().Disqualify(ClientOfA, OwnerB));

        _clientRepo.Verify(r => r.Update(It.IsAny<Client>()), Times.Never);
    }

    [Fact]
    public void ClientDelete_ShouldThrowNotFoundAndNotDelete_WhenClientIsOfAnotherOwner()
    {
        Assert.Throws<NotFoundException>(() => ClientService().Delete(ClientOfA, OwnerB));

        _clientRepo.Verify(r => r.Delete(It.IsAny<long>()), Times.Never);
    }

    [Fact]
    public void ClientExport_ShouldThrowNotFoundAndNotListClients_WhenCampaignIsOfAnotherOwner()
    {
        // ClientController.Export reads the data through ClientService.ListByCampaign
        Assert.Throws<NotFoundException>(() => ClientService().ListByCampaign(CampaignOfA, OwnerB));

        _clientRepo.Verify(r => r.ListClients(It.IsAny<long>()), Times.Never);
    }

    [Fact]
    public void ClientExport_ShouldReturnClients_WhenCampaignIsOwned()
    {
        var clients = ClientService().ListByCampaign(CampaignOfA, OwnerA);

        Assert.Single(clients);
    }

    // ---------- Submission ----------

    [Fact]
    public void SubmissionListByCampaign_ShouldThrowNotFound_WhenCampaignIsOfAnotherOwner()
    {
        Assert.Throws<NotFoundException>(() => SubmissionService().ListByCampaign(CampaignOfA, OwnerB));

        _submissionRepo.Verify(r => r.ListByCampaign(It.IsAny<long>()), Times.Never);
    }

    [Fact]
    public void SubmissionModerate_ShouldThrowNotFoundAndNotWrite_WhenSubmissionIsOfAnotherOwner()
    {
        // SubmissionController.Moderate dispatches to Approve (status 1) or Reject (status 2)
        Assert.Throws<NotFoundException>(() => SubmissionService().Approve(SubmissionOfA, OwnerB));
        Assert.Throws<NotFoundException>(() => SubmissionService().Reject(SubmissionOfA, OwnerB));

        _submissionRepo.Verify(r => r.Update(It.IsAny<Submission>()), Times.Never);
    }
}
