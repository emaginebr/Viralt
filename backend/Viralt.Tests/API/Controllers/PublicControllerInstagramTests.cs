using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using Viralt.API.Controllers;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.Domain.Validators;
using Viralt.DTO.Campaign;
using Viralt.DTO.Storage;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;
using Viralt.Infra.Repository;

using Viralt.Tests.Helpers;

namespace Viralt.Tests.API.Controllers;

/// <summary>
/// Feature 011 — Instagram actions through the HTTP surface. They are honor system only:
/// <c>POST api/Public/complete-entry</c> credits the points at once (also for publish post, 57, and for
/// legacy rows saved with <c>require_verification = true</c>); <c>POST api/Public/submit-entry</c>
/// refuses them (200, <c>sucesso: false</c>, <c>entry_type_unavailable</c>) and the owner's moderation
/// list never shows them. Real services and repositories over an in-memory context; storage mocked.
/// </summary>
public class PublicControllerInstagramTests : IDisposable
{
    private const long Owner = 7;
    private const string TokenA = "secret-token-instagram-a";
    private const string Post = "https://www.instagram.com/p/C1a2B3c4D5e/";
    private const string Profile = "https://www.instagram.com/marca/";

    private readonly ViraltContext _context;
    private readonly Mock<IImageAppService> _storage = new();
    private readonly EntrySubmissionService _submissions;
    private readonly PublicController _public;
    private readonly ClientController _moderation;

    private readonly Campaign _campaign;
    private readonly Client _clientA;
    private readonly CampaignEntry _tagFriends; // 55, legacy require_verification = true
    private readonly CampaignEntry _publish;    // 57, daily
    private readonly CampaignEntry _like;       // 53

    public PublicControllerInstagramTests()
    {
        var options = new DbContextOptionsBuilder<ViraltContext>()
            .UseInMemoryDatabase($"public-instagram-{Guid.NewGuid():N}")
            .Options;
        _context = new ViraltContext(options);

        _campaign = new Campaign { UserId = Owner, Title = "Campanha", Slug = "campanha-ig", Status = 2, IsPublished = true, Timezone = "America/Sao_Paulo" };
        _context.Campaigns.Add(_campaign);
        _context.SaveChanges();

        _clientA = new Client { CampaignId = _campaign.CampaignId, Token = TokenA, ReferralToken = "REFIGAAAAAAA", Name = "Ana", Email = "ana@example.com", CreatedAt = new DateTime(2026, 11, 1), TotalEntries = 1 };
        _context.Clients.Add(_clientA);
        _tagFriends = new CampaignEntry { CampaignId = _campaign.CampaignId, EntryType = (int)EntryActionType.InstagramTagFriends, Title = "Marque 2 amigos", Entries = 3, TargetUrl = Post, MinMentions = 2, RequireVerification = true };
        _publish = new CampaignEntry { CampaignId = _campaign.CampaignId, EntryType = (int)EntryActionType.InstagramPublishPost, Title = "Publique", Entries = 10, TargetUrl = Profile, EntryLabel = "#marca", Daily = true };
        _like = new CampaignEntry { CampaignId = _campaign.CampaignId, EntryType = (int)EntryActionType.InstagramLike, Title = "Curta", Entries = 1, TargetUrl = Post };
        _context.CampaignEntries.AddRange(_tagFriends, _publish, _like);
        _context.SaveChanges();

        _storage
            .Setup(s => s.UploadSubmissionAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Stream _, string folder, CancellationToken _) =>
                new ImageUploadResult { Key = $"{folder}/{Guid.NewGuid():N}.jpg", ContentType = "image/jpeg", Size = 4 });

        var campaignRepository = new CampaignRepository(_context);
        var clientRepository = new ClientRepository(_context);
        var entryRepository = new CampaignEntryRepository(_context);
        var clientEntryRepository = new ClientEntryRepository(_context);
        var completion = new EntryCompletionService(clientRepository, entryRepository, campaignRepository, clientEntryRepository);
        _submissions = new EntrySubmissionService(completion, clientEntryRepository, clientRepository, entryRepository,
            campaignRepository, _storage.Object);

        _public = new PublicController(
            new ClientService(clientRepository, campaignRepository),
            new CampaignService(campaignRepository, new BrandRepository(_context), entryRepository, new UserRepository(_context), new Mock<IImageAppService>().Object, new Mock<ICampaignImageCleanupService>().Object, new CampaignValidator(), TestPlans.Unlimited()),
            new ReferralService(new ReferralRepository(_context), clientRepository),
            completion,
            new Mock<ICampaignViewRepository<CampaignView>>().Object,
            campaignRepository,
            new Mock<ISubmissionService>().Object,
            new Mock<IEmailConfirmationService>().Object,
            new Mock<IEmailInviteService>().Object);

        _moderation = new ClientController(new Mock<IClientService>().Object, new Mock<IEntryAnswerService>().Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("sub", Owner.ToString()) }, "Test"))
                }
            }
        };
    }

    public void Dispose() => _context.Dispose();

    // ---------- helpers ----------

    private static IFormFile Screenshot() =>
        new FormFile(new MemoryStream(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }), 0, 4, "file", "print.jpg")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/jpeg"
        };

    private Task<IActionResult> Submit(CampaignEntry entry, IFormFile file = null) =>
        _public.SubmitEntry(new SubmitEntryRequest { Token = TokenA, EntryId = entry.EntryId, File = file },
            _submissions, CancellationToken.None);

    private IActionResult Complete(CampaignEntry entry) =>
        _public.CompleteEntry(new CompleteEntryRequest { Token = TokenA, EntryId = entry.EntryId, EntryValue = "ignorado" });

    private static EntryCompletionResult Body(IActionResult result) =>
        Assert.IsType<EntryCompletionResult>(Assert.IsType<OkObjectResult>(result).Value);

    private static void AssertRefused(IActionResult result, string code)
    {
        var body = Body(result);
        Assert.False(body.Sucesso);
        Assert.Equal(code, body.Code);
        Assert.False(string.IsNullOrWhiteSpace(body.Mensagem));
    }

    // ---------- complete-entry (honor system) ----------

    [Fact]
    public void CompleteEntry_ShouldCreditPointsImmediately_WhenPublishPost()
    {
        var body = Body(Complete(_publish));

        Assert.True(body.Sucesso, body.Code);
        Assert.Equal(10, body.EntriesEarned);
        Assert.Equal(1 + 10, body.TotalEntries);
        var row = Assert.Single(_context.ClientEntries);
        Assert.Equal(ClientEntryStatus.APPROVED, row.Status);
        Assert.Null(row.FileKey);
    }

    [Fact]
    public void CompleteEntry_ShouldCreditPointsImmediately_WhenTagFriendsWasSavedWithRequireVerification()
    {
        var body = Body(Complete(_tagFriends));

        Assert.True(body.Sucesso, body.Code);
        Assert.Equal(3, body.EntriesEarned);
        Assert.Equal(1 + 3, body.TotalEntries);

        // Once only (55).
        AssertRefused(Complete(_tagFriends), EntryCompletionCodes.ALREADY_COMPLETED);
    }

    [Fact]
    public void CompleteEntry_ShouldCreditPoints_WhenLike()
    {
        var body = Body(Complete(_like));

        Assert.True(body.Sucesso, body.Code);
        Assert.Equal(1, body.EntriesEarned);
        Assert.Equal(2, body.TotalEntries);
    }

    // ---------- submit-entry refuses Instagram ----------

    [Fact]
    public async Task SubmitEntry_ShouldReturnEntryTypeUnavailable_ForInstagramTasks()
    {
        AssertRefused(await Submit(_tagFriends, Screenshot()), EntryCompletionCodes.ENTRY_TYPE_UNAVAILABLE);
        AssertRefused(await Submit(_publish, Screenshot()), EntryCompletionCodes.ENTRY_TYPE_UNAVAILABLE);
        AssertRefused(await Submit(_like), EntryCompletionCodes.ENTRY_TYPE_UNAVAILABLE);

        Assert.Empty(_context.ClientEntries);
        _storage.Verify(s => s.UploadSubmissionAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ---------- moderation list ----------

    [Fact]
    public async Task Submissions_ShouldNotListInstagramCompletions()
    {
        Assert.True(Body(Complete(_publish)).Sucesso);
        Assert.True(Body(Complete(_tagFriends)).Sucesso);

        var result = await _moderation.Submissions(_campaign.CampaignId, null, _submissions);

        Assert.Empty(Assert.IsType<List<EntrySubmissionInfo>>(Assert.IsType<OkObjectResult>(result).Value));
    }
}
