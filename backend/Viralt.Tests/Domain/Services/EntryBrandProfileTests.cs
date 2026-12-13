using Microsoft.EntityFrameworkCore;
using Moq;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.Domain.Validators;
using Viralt.DTO.Brand;
using Viralt.DTO.Campaign;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.Repository;
using Viralt.Infra.Repository;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T032 (feature 014, US3, research R2/R3) — entries that use the brand profile × content links in
/// <see cref="CampaignEntryService"/>: missing profile → 400 <c>BRAND_PROFILE_MISSING</c> with the network,
/// <c>targetUrl</c> not stored and resolved on read (follows the brand changes), VisitPage with the brand
/// website, content links accepted/refused per network (x.com ≡ twitter.com), Instagram 2/52 forced to the
/// profile, 53–56 ignore <c>useBrandProfile</c>, legacy campaigns without brand keep the old rules, and
/// <see cref="EntryCompletionService"/> completes an entry whose link is the brand profile.
/// (<c>BRAND_PROFILE_IN_USE</c> when a used profile is removed is covered by <c>BrandServiceTests</c>.)
/// </summary>
public class EntryBrandProfileTests
{
    private const long Owner = 1;
    private const long CampaignId = 100;
    private const long LegacyCampaignId = 101;
    private const long BrandId = 9;
    private const long EntryId = 45;

    private const string Instagram = "https://www.instagram.com/pontua/";
    private const string TikTok = "https://www.tiktok.com/@pontua";
    private const string Website = "https://pontua.app";

    private readonly Mock<ICampaignEntryRepository<CampaignEntry>> _entryRepo = new();
    private readonly Mock<ICampaignRepository<Campaign>> _campaignRepo = new();
    private readonly Mock<IBrandRepository<Brand>> _brandRepo = new();
    private readonly Brand _brand;
    private readonly CampaignEntryService _sut;

    public EntryBrandProfileTests()
    {
        _entryRepo.Setup(r => r.Insert(It.IsAny<CampaignEntry>())).Returns<CampaignEntry>(e => e);
        _entryRepo.Setup(r => r.Update(It.IsAny<CampaignEntry>())).Returns<CampaignEntry>(e => e);
        _entryRepo.Setup(r => r.ListEntries(It.IsAny<long>())).Returns(new List<CampaignEntry>());

        _campaignRepo.Setup(r => r.GetById(CampaignId))
            .Returns(new Campaign { CampaignId = CampaignId, UserId = Owner, Title = "Campanha", Slug = "campanha", BrandId = BrandId });
        _campaignRepo.Setup(r => r.GetById(LegacyCampaignId))
            .Returns(new Campaign { CampaignId = LegacyCampaignId, UserId = Owner, Title = "Legado", Slug = "legado" });

        _brand = new Brand
        {
            BrandId = BrandId, UserId = Owner, Name = "Pontua", WebsiteUrl = Website,
            Profiles = new List<BrandProfile>
            {
                Profile(BrandNetwork.Instagram, Instagram),
                Profile(BrandNetwork.TikTok, TikTok),
                // Registered on the old domain: content links on x.com must still be accepted.
                Profile(BrandNetwork.X, "https://twitter.com/pontua"),
                Profile(BrandNetwork.YouTube, "https://www.youtube.com/@pontua"),
                Profile(BrandNetwork.Link, "https://apps.apple.com/app/id123", "App Store")
            }
        };
        _brandRepo.Setup(r => r.GetById(BrandId)).Returns(_brand);

        _sut = new CampaignEntryService(_entryRepo.Object, _campaignRepo.Object, new CampaignEntryValidator(), TestPlans.Unlimited(), _brandRepo.Object);
    }

    private static BrandProfile Profile(BrandNetwork network, string url, string label = null) =>
        new() { BrandId = BrandId, Network = (int)network, Url = url, Label = label };

    private void RemoveProfile(BrandNetwork network) =>
        _brand.Profiles = _brand.Profiles.Where(p => p.Network != (int)network).ToList();

    private static CampaignEntryDefinitionInfo Entry(EntryActionType type, bool useBrandProfile = false, string targetUrl = null,
        long campaignId = CampaignId, long entryId = 0) => new()
    {
        EntryId = entryId,
        CampaignId = campaignId,
        EntryType = (int)type,
        Title = "Tarefa " + type,
        Entries = 2,
        UseBrandProfile = useBrandProfile,
        TargetUrl = targetUrl,
        MinMentions = type == EntryActionType.InstagramTagFriends ? 1 : null
    };

    // ---------- brand profile: missing ----------

    [Fact]
    public void Insert_ShouldThrowBrandProfileMissing_WithTheNetwork_WhenBrandLacksTheProfile()
    {
        RemoveProfile(BrandNetwork.TikTok);

        var ex = Assert.Throws<BrandProfileMissingException>(() => _sut.Insert(Entry(EntryActionType.TikTok, useBrandProfile: true), Owner));

        Assert.Equal(BrandCodes.BRAND_PROFILE_MISSING, ex.Code);
        Assert.Equal((int)BrandNetwork.TikTok, ex.Network);
        Assert.Contains("TikTok", ex.Message);
        _entryRepo.Verify(r => r.Insert(It.IsAny<CampaignEntry>()), Times.Never);
    }

    [Fact]
    public void Insert_ShouldThrowBrandProfileMissing_WithoutNetwork_WhenVisitPageAndBrandHasNoWebsite()
    {
        _brand.WebsiteUrl = null;

        var ex = Assert.Throws<BrandProfileMissingException>(() => _sut.Insert(Entry(EntryActionType.VisitPage, useBrandProfile: true), Owner));

        Assert.Equal(BrandCodes.BRAND_PROFILE_MISSING, ex.Code);
        Assert.Null(ex.Network);
        Assert.Equal(CampaignEntryService.MSG_BRAND_WEBSITE_MISSING, ex.Message);
    }

    [Fact]
    public void Insert_ShouldThrowBrandProfileMissing_OnUpdateToo()
    {
        RemoveProfile(BrandNetwork.YouTube);
        _entryRepo.Setup(r => r.GetById(EntryId))
            .Returns(new CampaignEntry { EntryId = EntryId, CampaignId = CampaignId, EntryType = (int)EntryActionType.YouTube, TargetUrl = "https://www.youtube.com/@pontua" });

        var ex = Assert.Throws<BrandProfileMissingException>(() =>
            _sut.Update(Entry(EntryActionType.YouTube, useBrandProfile: true, entryId: EntryId), Owner));

        Assert.Equal((int)BrandNetwork.YouTube, ex.Network);
        _entryRepo.Verify(r => r.Update(It.IsAny<CampaignEntry>()), Times.Never);
    }

    // ---------- brand profile: resolved ----------

    [Fact]
    public void Insert_ShouldNotStoreTheTarget_AndReturnTheBrandProfile()
    {
        var saved = _sut.Insert(Entry(EntryActionType.TikTok, useBrandProfile: true, targetUrl: "https://www.tiktok.com/@outra"), Owner);

        _entryRepo.Verify(r => r.Insert(It.Is<CampaignEntry>(e => e.UseBrandProfile && e.TargetUrl == null)), Times.Once);
        Assert.True(saved.UseBrandProfile);
        Assert.Equal(TikTok, saved.TargetUrl);
    }

    [Fact]
    public void Insert_ShouldUseTheBrandWebsite_ForVisitPage()
    {
        var saved = _sut.Insert(Entry(EntryActionType.VisitPage, useBrandProfile: true), Owner);

        _entryRepo.Verify(r => r.Insert(It.Is<CampaignEntry>(e => e.UseBrandProfile && e.TargetUrl == null)), Times.Once);
        Assert.Equal(Website, saved.TargetUrl);
    }

    [Fact]
    public void ListByCampaign_ShouldResolveTheProfile_AndFollowTheBrandChanges()
    {
        _entryRepo.Setup(r => r.ListEntries(CampaignId)).Returns(new List<CampaignEntry>
        {
            new() { EntryId = 1, CampaignId = CampaignId, EntryType = (int)EntryActionType.TikTok, UseBrandProfile = true, SortOrder = 0 },
            new() { EntryId = 2, CampaignId = CampaignId, EntryType = (int)EntryActionType.VisitPage, UseBrandProfile = true, SortOrder = 1 },
            new() { EntryId = 3, CampaignId = CampaignId, EntryType = (int)EntryActionType.X, TargetUrl = "https://x.com/pontua/status/1", SortOrder = 2 }
        });

        var before = _sut.ListByCampaign(CampaignId, Owner);
        Assert.Equal(new[] { TikTok, Website, "https://x.com/pontua/status/1" }, before.Select(e => e.TargetUrl));
        Assert.Equal(new[] { true, true, false }, before.Select(e => e.UseBrandProfile));

        // The organizer edits the brand: every entry that uses the profile follows it.
        _brand.Profiles.Single(p => p.Network == (int)BrandNetwork.TikTok).Url = "https://www.tiktok.com/@pontua.oficial";
        _brand.WebsiteUrl = "https://pontua.com.br";

        var after = _sut.ListByCampaign(CampaignId, Owner);
        Assert.Equal(new[] { "https://www.tiktok.com/@pontua.oficial", "https://pontua.com.br", "https://x.com/pontua/status/1" },
            after.Select(e => e.TargetUrl));
    }

    // ---------- content links per network ----------

    [Theory]
    [InlineData(EntryActionType.VisitPage, "https://pontua.app/promo")]
    [InlineData(EntryActionType.VisitPage, "https://www.pontua.app")]
    [InlineData(EntryActionType.VisitPage, "https://blog.pontua.app/post-1")]
    [InlineData(EntryActionType.DownloadApp, "https://apps.apple.com/app/id123")]
    [InlineData(EntryActionType.DownloadApp, "https://pontua.app/app")]
    [InlineData(EntryActionType.X, "https://x.com/pontua/status/1")]
    [InlineData(EntryActionType.X, "https://twitter.com/pontua/status/1")]
    [InlineData(EntryActionType.X, "https://mobile.twitter.com/Pontua/status/2")]
    [InlineData(EntryActionType.TikTok, "https://www.tiktok.com/@pontua/video/123")]
    [InlineData(EntryActionType.YouTube, "https://www.youtube.com/watch?v=abc")]
    [InlineData(EntryActionType.YouTube, "https://youtu.be/abc")]
    [InlineData(EntryActionType.InstagramLike, "https://www.instagram.com/p/ABC123/")]
    public void Insert_ShouldAcceptAContentLinkOfTheBrand(EntryActionType type, string url)
    {
        var saved = _sut.Insert(Entry(type, targetUrl: url), Owner);

        Assert.False(saved.UseBrandProfile);
        Assert.NotNull(saved.TargetUrl);
        _entryRepo.Verify(r => r.Insert(It.Is<CampaignEntry>(e => !e.UseBrandProfile && e.TargetUrl != null)), Times.Once);
    }

    [Fact]
    public void Insert_ShouldAcceptXAndTwitter_WhenTheProfileIsOnXCom()
    {
        _brand.Profiles.Single(p => p.Network == (int)BrandNetwork.X).Url = "https://x.com/pontua";

        Assert.NotNull(_sut.Insert(Entry(EntryActionType.X, targetUrl: "https://twitter.com/pontua/status/9"), Owner));
        Assert.NotNull(_sut.Insert(Entry(EntryActionType.X, targetUrl: "https://x.com/pontua/status/9"), Owner));
    }

    [Theory]
    [InlineData(EntryActionType.VisitPage, "https://outro-site.com")]
    [InlineData(EntryActionType.VisitPage, "https://pontua.app.golpe.com")]
    [InlineData(EntryActionType.DownloadApp, "https://play.google.com/store/apps/details?id=outra")]
    [InlineData(EntryActionType.DownloadApp, "https://apps.apple.com/app/id999")]
    [InlineData(EntryActionType.X, "https://x.com/outra/status/1")]
    [InlineData(EntryActionType.X, "https://twitter.com/pontua2/status/1")]
    [InlineData(EntryActionType.TikTok, "https://www.tiktok.com/@outra/video/123")]
    [InlineData(EntryActionType.TikTok, "https://www.youtube.com/watch?v=abc")]
    [InlineData(EntryActionType.Facebook, "https://www.facebook.com/pontua/posts/1")]
    public void Insert_ShouldRefuseAContentLinkOutsideTheBrand(EntryActionType type, string url)
    {
        var ex = Assert.Throws<DomainValidationException>(() => _sut.Insert(Entry(type, targetUrl: url), Owner));

        Assert.Equal(BrandCodes.URL_NOT_FROM_BRAND, ex.Code);
        Assert.Contains(CampaignEntryService.URL_NOT_FROM_BRAND_ERROR, ex.Errors);
        _entryRepo.Verify(r => r.Insert(It.IsAny<CampaignEntry>()), Times.Never);
    }

    [Fact]
    public void Insert_ShouldRefuseAnInstagramPost_WhenTheBrandHasNoInstagramProfile()
    {
        RemoveProfile(BrandNetwork.Instagram);

        var ex = Assert.Throws<DomainValidationException>(() =>
            _sut.Insert(Entry(EntryActionType.InstagramLike, targetUrl: "https://www.instagram.com/p/ABC123/"), Owner));

        Assert.Equal(BrandCodes.URL_NOT_FROM_BRAND, ex.Code);
    }

    // ---------- Instagram 2 / 52 forced, 53–56 ignore useBrandProfile ----------

    [Theory]
    [InlineData(EntryActionType.InstagramFollow, null)]
    [InlineData(EntryActionType.InstagramFollow, "https://www.instagram.com/outra/")]
    [InlineData(EntryActionType.InstagramVisitProfile, null)]
    [InlineData(EntryActionType.InstagramVisitProfile, "https://www.instagram.com/outra/")]
    public void Insert_ShouldForceTheBrandProfile_ForInstagramFollowAndVisitProfile(EntryActionType type, string sentUrl)
    {
        var saved = _sut.Insert(Entry(type, useBrandProfile: false, targetUrl: sentUrl), Owner);

        _entryRepo.Verify(r => r.Insert(It.Is<CampaignEntry>(e => e.UseBrandProfile && e.TargetUrl == null)), Times.Once);
        Assert.True(saved.UseBrandProfile);
        Assert.Equal(Instagram, saved.TargetUrl);
    }

    [Theory]
    [InlineData(EntryActionType.InstagramFollow)]
    [InlineData(EntryActionType.InstagramVisitProfile)]
    public void Insert_ShouldThrowBrandProfileMissing_ForInstagramProfileTypes_WhenBrandHasNoInstagram(EntryActionType type)
    {
        RemoveProfile(BrandNetwork.Instagram);

        var ex = Assert.Throws<BrandProfileMissingException>(() =>
            _sut.Insert(Entry(type, targetUrl: "https://www.instagram.com/pontua/"), Owner));

        Assert.Equal((int)BrandNetwork.Instagram, ex.Network);
    }

    [Theory]
    [InlineData(EntryActionType.InstagramLike)]
    [InlineData(EntryActionType.InstagramComment)]
    [InlineData(EntryActionType.InstagramTagFriends)]
    [InlineData(EntryActionType.InstagramShare)]
    public void Insert_ShouldIgnoreUseBrandProfile_ForInstagramPostTypes(EntryActionType type)
    {
        var saved = _sut.Insert(Entry(type, useBrandProfile: true, targetUrl: "https://www.instagram.com/p/ABC123/"), Owner);

        _entryRepo.Verify(r => r.Insert(It.Is<CampaignEntry>(e => !e.UseBrandProfile && e.TargetUrl == "https://www.instagram.com/p/ABC123/")), Times.Once);
        Assert.False(saved.UseBrandProfile);
        Assert.Equal("https://www.instagram.com/p/ABC123/", saved.TargetUrl);
    }

    [Theory]
    [InlineData(EntryActionType.InstagramLike)]
    [InlineData(EntryActionType.InstagramShare)]
    public void Insert_ShouldStillRequireThePost_ForInstagramPostTypesWithUseBrandProfile(EntryActionType type)
    {
        var ex = Assert.Throws<DomainValidationException>(() => _sut.Insert(Entry(type, useBrandProfile: true), Owner));

        Assert.Contains(CampaignEntryValidator.INSTAGRAM_POST_INVALID, ex.Errors);
    }

    [Fact]
    public void Insert_ShouldIgnoreUseBrandProfile_ForTypesWithoutUrl()
    {
        var dto = Entry(EntryActionType.SecretCode, useBrandProfile: true);
        dto.EntryValue = "SEGREDO";

        var saved = _sut.Insert(dto, Owner);

        Assert.False(saved.UseBrandProfile);
    }

    // ---------- legacy ----------

    [Theory]
    [InlineData(EntryActionType.VisitPage, "https://qualquer-site.com")]
    [InlineData(EntryActionType.TikTok, "https://www.tiktok.com/@outra")]
    [InlineData(EntryActionType.InstagramFollow, "https://www.instagram.com/outra/")]
    public void Insert_ShouldKeepTheOldRules_ForALegacyCampaignWithoutBrand(EntryActionType type, string url)
    {
        var saved = _sut.Insert(Entry(type, useBrandProfile: true, targetUrl: url, campaignId: LegacyCampaignId), Owner);

        Assert.False(saved.UseBrandProfile);
        Assert.Equal(url, saved.TargetUrl);
        _brandRepo.Verify(r => r.GetById(It.IsAny<long>()), Times.Never);
    }

    [Fact]
    public void Insert_ShouldStillRequireTheLink_ForALegacyCampaignWithoutBrand()
    {
        var ex = Assert.Throws<DomainValidationException>(() =>
            _sut.Insert(Entry(EntryActionType.VisitPage, useBrandProfile: true, campaignId: LegacyCampaignId), Owner));

        Assert.Null(ex.Code);
        Assert.NotEmpty(ex.Errors);
    }

    [Fact]
    public void ListByCampaign_ShouldKeepTheStoredLinkOfLegacyEntries()
    {
        _entryRepo.Setup(r => r.ListEntries(CampaignId)).Returns(new List<CampaignEntry>
        {
            new() { EntryId = 1, CampaignId = CampaignId, EntryType = (int)EntryActionType.VisitPage, TargetUrl = "https://qualquer-site.com" }
        });

        Assert.Equal("https://qualquer-site.com", Assert.Single(_sut.ListByCampaign(CampaignId, Owner)).TargetUrl);
    }

    [Fact]
    public void Update_ShouldValidateALegacyEntryAgainstTheBrand_WhenItIsEdited()
    {
        _entryRepo.Setup(r => r.GetById(EntryId))
            .Returns(new CampaignEntry { EntryId = EntryId, CampaignId = CampaignId, EntryType = (int)EntryActionType.VisitPage, TargetUrl = "https://qualquer-site.com" });

        var ex = Assert.Throws<DomainValidationException>(() =>
            _sut.Update(Entry(EntryActionType.VisitPage, targetUrl: "https://qualquer-site.com", entryId: EntryId), Owner));

        Assert.Equal(BrandCodes.URL_NOT_FROM_BRAND, ex.Code);
    }

    [Fact]
    public void Update_ShouldSwitchALegacyEntryToTheBrandProfile()
    {
        _entryRepo.Setup(r => r.GetById(EntryId))
            .Returns(new CampaignEntry { EntryId = EntryId, CampaignId = CampaignId, EntryType = (int)EntryActionType.VisitPage, TargetUrl = "https://qualquer-site.com" });

        var saved = _sut.Update(Entry(EntryActionType.VisitPage, useBrandProfile: true, targetUrl: "https://qualquer-site.com", entryId: EntryId), Owner);

        _entryRepo.Verify(r => r.Update(It.Is<CampaignEntry>(e => e.UseBrandProfile && e.TargetUrl == null)), Times.Once);
        Assert.Equal(Website, saved.TargetUrl);
    }
}

/// <summary>
/// T032 — <see cref="EntryCompletionService"/> with an entry that uses the brand profile (no own
/// <c>target_url</c>): it is completable and credits the points; a link entry with neither profile nor link
/// stays unavailable. Real repositories over an in-memory <see cref="ViraltContext"/>.
/// </summary>
public class EntryCompletionBrandProfileTests : IDisposable
{
    private const string Token = "secret-token-brand";
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 14, 0, 0, TimeSpan.Zero);

    private readonly ViraltContext _context;
    private readonly EntryCompletionService _sut;
    private readonly Campaign _campaign;
    private readonly Client _client;

    public EntryCompletionBrandProfileTests()
    {
        _context = new ViraltContext(new DbContextOptionsBuilder<ViraltContext>()
            .UseInMemoryDatabase($"entry-brand-{Guid.NewGuid():N}").Options);

        var brand = new Brand
        {
            UserId = 1, Name = "Pontua", Slug = "pontua", WebsiteUrl = "https://pontua.app", CreatedAt = new DateTime(2026, 11, 1),
            Profiles = new List<BrandProfile>
            {
                new() { Network = (int)BrandNetwork.TikTok, Url = "https://www.tiktok.com/@pontua", CreatedAt = new DateTime(2026, 11, 1) }
            }
        };
        _context.Brands.Add(brand);
        _context.SaveChanges();

        _campaign = new Campaign
        {
            UserId = 1, Title = "Campanha", Slug = "campanha", Status = 2, IsPublished = true,
            Timezone = "America/Sao_Paulo", BrandId = brand.BrandId
        };
        _context.Campaigns.Add(_campaign);
        _context.SaveChanges();

        _client = new Client
        {
            CampaignId = _campaign.CampaignId, Token = Token, ReferralToken = "REFBRAND0001",
            Name = "Ana", Email = "ana@example.com", CreatedAt = new DateTime(2026, 11, 1)
        };
        _context.Clients.Add(_client);
        _context.SaveChanges();

        _sut = new EntryCompletionService(new ClientRepository(_context), new CampaignEntryRepository(_context),
            new CampaignRepository(_context), new ClientEntryRepository(_context), new FixedTimeProvider(Now));
    }

    public void Dispose() => _context.Dispose();

    private CampaignEntry AddEntry(EntryActionType type, bool useBrandProfile, string targetUrl)
    {
        var entry = new CampaignEntry
        {
            CampaignId = _campaign.CampaignId, EntryType = (int)type, Title = "Tarefa", Entries = 3,
            UseBrandProfile = useBrandProfile, TargetUrl = targetUrl
        };
        _context.CampaignEntries.Add(entry);
        _context.SaveChanges();
        return entry;
    }

    [Theory]
    [InlineData(EntryActionType.TikTok)]
    [InlineData(EntryActionType.VisitPage)]
    [InlineData(EntryActionType.InstagramFollow)]
    public void Complete_ShouldCreditPoints_WhenTheEntryUsesTheBrandProfile(EntryActionType type)
    {
        var entry = AddEntry(type, useBrandProfile: true, targetUrl: null);

        var result = _sut.Complete(Token, entry.EntryId, null);

        Assert.True(result.Sucesso, result.Code);
        Assert.Equal(3, result.EntriesEarned);
        Assert.Equal(3, result.TotalEntries);
    }

    [Fact]
    public void IsCompletable_ShouldBeTrue_ForABrandProfileEntryWithoutOwnLink()
    {
        Assert.True(EntryCompletionService.IsCompletable(new CampaignEntry
        {
            EntryType = (int)EntryActionType.TikTok, UseBrandProfile = true, TargetUrl = null
        }));
    }

    [Fact]
    public void Complete_ShouldRefuse_WhenALinkEntryHasNeitherBrandProfileNorLink()
    {
        var entry = AddEntry(EntryActionType.TikTok, useBrandProfile: false, targetUrl: null);

        var result = _sut.Complete(Token, entry.EntryId, null);

        Assert.False(result.Sucesso);
        Assert.Equal(EntryCompletionCodes.ENTRY_TYPE_UNAVAILABLE, result.Code);
    }
}
