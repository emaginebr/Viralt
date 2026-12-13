using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Viralt.API.Controllers;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Domain.Validators;
using Viralt.Infra.Interfaces.Repository;
using Viralt.Infra.Repository;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.API.Controllers;

/// <summary>
/// Referral contract (T030, contracts/referral.md, SC-004). The referral resolution lives in
/// <see cref="PublicController.Register"/>, so the controller is exercised with the real services and
/// repositories over an in-memory <c>ViraltContext</c> (no PostgreSQL).
/// </summary>
public class PublicControllerTests : IDisposable
{
    private readonly ReferralFixture _db = new();
    private readonly PublicController _sut;

    public PublicControllerTests()
    {
        var campaignRepository = new CampaignRepository(_db.Context);
        var clientRepository = new ClientRepository(_db.Context);
        var campaignEntryRepository = new CampaignEntryRepository(_db.Context);

        _sut = new PublicController(
            new ClientService(clientRepository, campaignRepository),
            new CampaignService(campaignRepository, new BrandRepository(_db.Context), campaignEntryRepository, new UserRepository(_db.Context), new Mock<IImageAppService>().Object, new Mock<ICampaignImageCleanupService>().Object, new CampaignValidator(), TestPlans.Unlimited()),
            new ReferralService(new ReferralRepository(_db.Context), clientRepository),
            new EntryCompletionService(clientRepository, campaignEntryRepository, campaignRepository, new ClientEntryRepository(_db.Context)),
            new Mock<ICampaignViewRepository<CampaignView>>().Object,
            campaignRepository,
            new Mock<ISubmissionService>().Object,
            // Feature 010: e-mails of the registration and invites are out of these tests.
            new Mock<IEmailConfirmationService>().Object,
            new Mock<IEmailInviteService>().Object);
    }

    public void Dispose() => _db.Dispose();

    private static T Prop<T>(IActionResult result, string name)
    {
        var ok = Assert.IsType<OkObjectResult>(result);
        var property = ok.Value!.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase);
        Assert.NotNull(property);
        return (T)property!.GetValue(ok.Value)!;
    }

    private IActionResult Register(string email, string referralToken, string slug = ReferralFixture.SlugX) =>
        _sut.Register(new RegisterRequest
        {
            CampaignSlug = slug,
            Name = "Novo Participante",
            Email = email,
            ReferralToken = referralToken
        }).GetAwaiter().GetResult();

    private Client NewClient(string email) => _db.Context.Clients.Single(c => c.Email == email);

    private int ReloadEntries(Client client)
    {
        _db.Context.Entry(client).Reload();
        return client.TotalEntries;
    }

    // ---------- register ----------

    [Fact]
    public void Register_ShouldCreditReferralToA_WhenReferralTokenOfAIsUsed()
    {
        // Act
        var result = Register("bruno@example.com", ReferralFixture.ReferralTokenA);

        // Assert
        Assert.True(Prop<bool>(result, "sucesso"));
        var created = NewClient("bruno@example.com");
        Assert.Equal(_db.ClientA.ClientId, created.ReferredByClientId);

        var referral = Assert.Single(_db.Context.Referrals);
        Assert.Equal(_db.ClientA.ClientId, referral.ReferrerClientId);
        Assert.Equal(created.ClientId, referral.ReferredClientId);
        Assert.Equal(_db.CampaignX.CampaignId, referral.CampaignId);
        // Feature 009 (clarification Q2): no fixed bonus; campaign X has no refer-a-friend entry.
        Assert.Equal(0, referral.BonusEntriesAwarded);
        Assert.Equal(3, ReloadEntries(_db.ClientA));
    }

    [Fact]
    public void Register_ShouldCreditReferral_WhenReferralTokenHasSurroundingSpaces()
    {
        // Act
        Register("bruno@example.com", "  " + ReferralFixture.ReferralTokenA + " ");

        // Assert
        Assert.Equal(_db.ClientA.ClientId, NewClient("bruno@example.com").ReferredByClientId);
    }

    [Fact]
    public void Register_ShouldNotCreditReferral_WhenSecretTokenOfAIsUsedAsReferralToken()
    {
        // Act
        var result = Register("bruno@example.com", ReferralFixture.SecretTokenA);

        // Assert: treated as an unknown code, no error and no credit
        Assert.True(Prop<bool>(result, "sucesso"));
        Assert.Null(NewClient("bruno@example.com").ReferredByClientId);
        Assert.Empty(_db.Context.Referrals);
        Assert.Equal(3, ReloadEntries(_db.ClientA));
    }

    [Fact]
    public void Register_ShouldNotCreditReferral_WhenCodeBelongsToAnotherCampaign()
    {
        // Act: ClientC's public code is valid, but only in campaign Y
        var result = Register("bruno@example.com", ReferralFixture.ReferralTokenC, ReferralFixture.SlugX);

        // Assert
        Assert.True(Prop<bool>(result, "sucesso"));
        Assert.Null(NewClient("bruno@example.com").ReferredByClientId);
        Assert.Empty(_db.Context.Referrals);
        Assert.Equal(5, ReloadEntries(_db.ClientC));
    }

    [Fact]
    public void Register_ShouldNotCreditReferral_WhenCodeIsUnknown()
    {
        // Act
        var result = Register("bruno@example.com", "NAOEXISTE123");

        // Assert
        Assert.True(Prop<bool>(result, "sucesso"));
        Assert.Null(NewClient("bruno@example.com").ReferredByClientId);
        Assert.Empty(_db.Context.Referrals);
    }

    [Fact]
    public void Register_ShouldNotCreditSelfReferral_WhenEmailMatchesReferrerIgnoringCase()
    {
        // Act: GetByEmail is case-sensitive, so the duplicate check lets this through; the
        // self-referral guard (OrdinalIgnoreCase) must still refuse the credit.
        Register("ANA@example.com", ReferralFixture.ReferralTokenA);

        // Assert
        Assert.Empty(_db.Context.Referrals);
        Assert.Equal(3, ReloadEntries(_db.ClientA));
    }

    [Fact]
    public void Register_ShouldReturnPublicReferralLinkDistinctFromSecretToken_WhenSucceeds()
    {
        // Act
        var result = Register("bruno@example.com", null);

        // Assert
        var token = Prop<string>(result, "token");
        var referralLink = Prop<string>(result, "referralLink");
        var created = NewClient("bruno@example.com");

        Assert.Equal(created.Token, token);
        Assert.Equal(created.ReferralToken, referralLink);
        Assert.NotEqual(token, referralLink);
        Assert.Equal(ClientService.REFERRAL_TOKEN_LENGTH, referralLink.Length);
    }

    [Fact]
    public void Register_ShouldNotCreditReferral_WhenNewcomerUsesReferralTokenReturnedToAnotherNewcomer()
    {
        // Arrange: B registers and receives its own public code
        var first = Register("bruno@example.com", null);
        var codeOfB = Prop<string>(first, "referralLink");
        var secretOfB = Prop<string>(first, "token");

        // Act: D uses B's secret token, E uses B's public code
        Register("dani@example.com", secretOfB);
        Register("edu@example.com", codeOfB);

        // Assert
        Assert.Null(NewClient("dani@example.com").ReferredByClientId);
        Assert.Equal(NewClient("bruno@example.com").ClientId, NewClient("edu@example.com").ReferredByClientId);
        Assert.Single(_db.Context.Referrals);
    }

    // ---------- complete-entry (SC-004) ----------

    [Fact]
    public void CompleteEntry_ShouldFailWithoutTouchingA_WhenReferralTokenOfAIsSentAsToken()
    {
        // Arrange
        var entriesBefore = _db.Context.ClientEntries.Count();

        // Act
        var result = _sut.CompleteEntry(new CompleteEntryRequest
        {
            Token = ReferralFixture.ReferralTokenA,
            EntryId = _db.EntryOfX.EntryId
        });

        // Assert: same answer as an unknown token, no data of A
        Assert.False(Prop<bool>(result, "sucesso"));
        Assert.Equal("Client not found", Prop<string>(result, "mensagem"));
        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Null(Assert.IsType<EntryCompletionResult>(ok.Value).TotalEntries);
        Assert.Equal(entriesBefore, _db.Context.ClientEntries.Count());
        Assert.Equal(3, ReloadEntries(_db.ClientA));
    }

    [Fact]
    public void CompleteEntry_ShouldAnswerExactlyLikeUnknownToken_WhenReferralTokenIsSent()
    {
        // Act
        var withReferral = _sut.CompleteEntry(new CompleteEntryRequest { Token = ReferralFixture.ReferralTokenA, EntryId = _db.EntryOfX.EntryId });
        var withUnknown = _sut.CompleteEntry(new CompleteEntryRequest { Token = "nao-existe", EntryId = _db.EntryOfX.EntryId });

        // Assert
        Assert.Equal(Prop<string>(withUnknown, "mensagem"), Prop<string>(withReferral, "mensagem"));
        Assert.Equal(Prop<bool>(withUnknown, "sucesso"), Prop<bool>(withReferral, "sucesso"));
    }

    // ---------- complete-entry delegated to IEntryCompletionService (T033) ----------

    private CampaignEntry AddEntryOfX(int entries)
    {
        var entry = new CampaignEntry
        {
            CampaignId = _db.CampaignX.CampaignId,
            EntryType = (int)EntryActionType.VisitPage,
            Title = "Outra visita",
            Entries = entries,
            TargetUrl = "https://exemplo.com/outra"
        };
        _db.Context.CampaignEntries.Add(entry);
        _db.Context.SaveChanges();
        return entry;
    }

    private static EntryCompletionResult Result(IActionResult result) =>
        Assert.IsType<EntryCompletionResult>(Assert.IsType<OkObjectResult>(result).Value);

    [Fact]
    public void CompleteEntry_ShouldReturnPointsAndNewTotal_WhenSecretTokenCompletesAvailableEntry()
    {
        // Arrange: A has 3 points
        var entry = AddEntryOfX(entries: 5);

        // Act
        var result = Result(_sut.CompleteEntry(new CompleteEntryRequest { Token = ReferralFixture.SecretTokenA, EntryId = entry.EntryId }));

        // Assert
        Assert.True(result.Sucesso);
        Assert.Null(result.Code);
        Assert.Equal(5, result.EntriesEarned);
        Assert.Equal(8, result.TotalEntries);
        Assert.NotNull(result.CompletedAt);
        Assert.Equal(8, ReloadEntries(_db.ClientA));
        Assert.Single(_db.Context.ClientEntries, c => c.EntryId == entry.EntryId && c.ClientId == _db.ClientA.ClientId);
    }

    [Fact]
    public void CompleteEntry_ShouldReturn200WithCode_WhenEntryWasAlreadyCompleted()
    {
        // Act: A already completed EntryOfX in the fixture
        var action = _sut.CompleteEntry(new CompleteEntryRequest { Token = ReferralFixture.SecretTokenA, EntryId = _db.EntryOfX.EntryId });

        // Assert
        var result = Result(action);
        Assert.False(result.Sucesso);
        Assert.Equal(EntryCompletionCodes.ALREADY_COMPLETED, result.Code);
        Assert.Equal(3, ReloadEntries(_db.ClientA));
    }

    [Fact]
    public void CompleteEntry_ShouldReturnClientNotFoundCode_WhenReferralTokenIsSent()
    {
        var result = Result(_sut.CompleteEntry(new CompleteEntryRequest { Token = ReferralFixture.ReferralTokenA, EntryId = _db.EntryOfX.EntryId }));

        Assert.Equal(EntryCompletionCodes.CLIENT_NOT_FOUND, result.Code);
    }

    [Fact]
    public void CompleteEntry_ShouldReturnEntryNotFoundCode_WhenEntryBelongsToAnotherCampaign()
    {
        // Act: ClientC (campaign Y) tries the entry of campaign X
        var result = Result(_sut.CompleteEntry(new CompleteEntryRequest { Token = ReferralFixture.SecretTokenC, EntryId = _db.EntryOfX.EntryId }));

        // Assert
        Assert.Equal(EntryCompletionCodes.ENTRY_NOT_FOUND, result.Code);
        Assert.Equal(5, ReloadEntries(_db.ClientC));
    }

    [Fact]
    public void CompleteEntry_ShouldReturnInvalidRequestCode_WhenBodyIsNull()
    {
        var result = Result(_sut.CompleteEntry(null));

        Assert.False(result.Sucesso);
        Assert.Equal(EntryCompletionCodes.INVALID_REQUEST, result.Code);
    }
}
