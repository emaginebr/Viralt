using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Viralt.API.Controllers;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.Domain.Validators;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;
using Viralt.Infra.Repository;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.API.Controllers;

/// <summary>
/// T014 (feature 009, US1, contracts/api.md §7) — <see cref="PublicController.Register"/> with the
/// refer-a-friend entry: the referral is always recorded, the referrer earns the points of the entry
/// (no fixed bonus), the limit is honored, and a participant cannot refer himself with the same
/// e-mail. Real services and repositories over an in-memory context (<see cref="ReferralFixture"/>:
/// A has 3 points and completed the optional visit-page entry of campaign X).
/// </summary>
public class PublicControllerReferralEntryTests : IDisposable
{
    private readonly ReferralFixture _db = new();
    private readonly PublicController _sut;

    public PublicControllerReferralEntryTests()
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

    private CampaignEntry AddReferralEntry(int entries, int? limit = null, int unlockAfterPoints = 0)
    {
        var entry = new CampaignEntry
        {
            CampaignId = _db.CampaignX.CampaignId,
            EntryType = (int)EntryActionType.ReferAFriend,
            Title = "Indique amigos",
            Entries = entries,
            ReferralLimit = limit,
            UnlockAfterPoints = unlockAfterPoints
        };
        _db.Context.CampaignEntries.Add(entry);
        _db.Context.SaveChanges();
        return entry;
    }

    private static T Prop<T>(IActionResult result, string name)
    {
        var ok = Assert.IsType<OkObjectResult>(result);
        var property = ok.Value!.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase);
        Assert.NotNull(property);
        return (T)property!.GetValue(ok.Value)!;
    }

    private IActionResult Register(string email, string referralToken = ReferralFixture.ReferralTokenA) =>
        _sut.Register(new RegisterRequest
        {
            CampaignSlug = ReferralFixture.SlugX,
            Name = "Amigo",
            Email = email,
            ReferralToken = referralToken
        }).GetAwaiter().GetResult();

    private int TotalOfA()
    {
        _db.Context.Entry(_db.ClientA).Reload();
        return _db.ClientA.TotalEntries;
    }

    [Fact]
    public void Register_ShouldCreditReferralEntryPoints_WhenCampaignHasReferAFriend()
    {
        var entry = AddReferralEntry(entries: 5);

        var result = Register("bruno@example.com");

        Assert.True(Prop<bool>(result, "sucesso"));
        Assert.Equal(0, Prop<int>(result, "totalEntries")); // the friend's answer does not change
        Assert.Equal(3 + 5, TotalOfA());
        var referral = Assert.Single(_db.Context.Referrals);
        Assert.Equal(5, referral.BonusEntriesAwarded);
        Assert.Equal(entry.EntryId, referral.EntryId);
        var row = Assert.Single(_db.Context.ClientEntries.Where(c => c.EntryId == entry.EntryId));
        Assert.Equal(_db.ClientA.ClientId, row.ClientId);
        Assert.Equal(5, row.EntriesEarned);
    }

    [Fact]
    public void Register_ShouldRecordReferralWithoutPoints_WhenLimitIsReached()
    {
        AddReferralEntry(entries: 2, limit: 1);

        Register("bruno@example.com");
        var result = Register("carla@example.com");

        Assert.True(Prop<bool>(result, "sucesso")); // the friend's registration works normally
        Assert.Equal(3 + 2, TotalOfA());
        Assert.Equal(new[] { 2, 0 }, _db.Context.Referrals.OrderBy(r => r.ReferralId).Select(r => r.BonusEntriesAwarded));
    }

    [Fact]
    public void Register_ShouldRecordReferralWithoutPoints_WhenEntryIsLockedForReferrer()
    {
        AddReferralEntry(entries: 2, unlockAfterPoints: 10); // A has 3 points

        Register("bruno@example.com");

        var referral = Assert.Single(_db.Context.Referrals);
        Assert.Equal(0, referral.BonusEntriesAwarded);
        Assert.Null(referral.EntryId);
        Assert.Equal(3, TotalOfA());
    }

    [Theory]
    [InlineData(ReferralFixture.EmailA)]
    [InlineData("  ANA@Example.com ")]
    public void Register_ShouldNotRecordReferral_WhenParticipantUsesOwnLinkWithSameEmail(string email)
    {
        AddReferralEntry(entries: 5);

        var result = Register(email);

        Assert.False(Prop<bool>(result, "sucesso"));
        Assert.Empty(_db.Context.Referrals);
        Assert.Equal(3, TotalOfA());
        Assert.Single(_db.Context.Clients.Where(c => c.CampaignId == _db.CampaignX.CampaignId && c.Email.ToLower() == ReferralFixture.EmailA));
    }
}
