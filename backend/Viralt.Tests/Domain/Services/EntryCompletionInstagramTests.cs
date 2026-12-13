using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Moq;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.Domain.Utils;
using Viralt.Domain.Validators;
using Viralt.DTO.Campaign;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.Repository;
using Viralt.Infra.Migrations;
using Viralt.Infra.Repository;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T014 (feature 011, US1, research R9/R10) — Instagram actions on <c>complete-entry</c>: every type
/// (publish post 57 included, and legacy rows with <c>require_verification = true</c>) is honor system,
/// completes like a link (points now, <c>entryValue</c> ignored) and refuses a second completion;
/// daily visit/share/publish (52/56/57) by calendar day in the campaign time zone; once-only 2/53/54/55;
/// mandatory / unlock and the general rules still apply. Also the owner's <c>stats</c> per entry,
/// the normalization done by <see cref="CampaignEntryService"/> on save and the data rule of the
/// <c>InstagramEntryMethods</c> migration (legacy daily follow → once only, completions kept).
/// Real repositories over an in-memory <see cref="ViraltContext"/>.
/// </summary>
public class EntryCompletionInstagramTests : IDisposable
{
    private const long Owner = 1;
    private const string TokenA = "secret-token-a";
    private const string TokenB = "secret-token-b";
    private const string SaoPaulo = "America/Sao_Paulo";
    private const string Profile = "https://www.instagram.com/marca/";
    private const string Post = "https://www.instagram.com/p/C1a2B3c4D5e/";

    // 2026-12-01 14:00 UTC = 11:00 in São Paulo (UTC-3, no DST).
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 14, 0, 0, TimeSpan.Zero);

    private readonly ViraltContext _context;
    private readonly FixedTimeProvider _clock = new(Now);
    private readonly EntryCompletionService _sut;
    private readonly CampaignEntryService _entryService;

    private readonly Campaign _campaign;
    private readonly Campaign _otherCampaign;
    private readonly Client _clientA;
    private readonly Client _clientB;

    public EntryCompletionInstagramTests()
    {
        var options = new DbContextOptionsBuilder<ViraltContext>()
            .UseInMemoryDatabase($"entry-completion-instagram-{Guid.NewGuid():N}")
            .Options;
        _context = new ViraltContext(options);

        _campaign = new Campaign { UserId = Owner, Title = "Campanha", Slug = "campanha", Status = 2, IsPublished = true, Timezone = SaoPaulo };
        _otherCampaign = new Campaign { UserId = Owner, Title = "Outra", Slug = "outra", Status = 2, IsPublished = true, Timezone = SaoPaulo };
        _context.Campaigns.AddRange(_campaign, _otherCampaign);
        _context.SaveChanges();

        _clientA = new Client { CampaignId = _campaign.CampaignId, Token = TokenA, ReferralToken = "REFAAAAAAAAA", Name = "Ana", Email = "ana@example.com", CreatedAt = new DateTime(2026, 11, 1) };
        _clientB = new Client { CampaignId = _campaign.CampaignId, Token = TokenB, ReferralToken = "REFBBBBBBBBB", Name = "Bruno", Email = "bruno@example.com", CreatedAt = new DateTime(2026, 11, 1) };
        _context.Clients.AddRange(_clientA, _clientB);
        _context.SaveChanges();

        var entryRepository = new CampaignEntryRepository(_context);
        var campaignRepository = new CampaignRepository(_context);
        _sut = new EntryCompletionService(new ClientRepository(_context), entryRepository, campaignRepository,
            new ClientEntryRepository(_context), _clock);
        _entryService = new CampaignEntryService(entryRepository, campaignRepository, new CampaignEntryValidator(), TestPlans.Unlimited());
    }

    public void Dispose() => _context.Dispose();

    // ---------- helpers ----------

    private static string DefaultTarget(EntryActionType type) => type switch
    {
        EntryActionType.InstagramFollow or EntryActionType.InstagramVisitProfile => Profile,
        EntryActionType.InstagramPublishPost => null,
        _ => Post
    };

    private CampaignEntry AddEntry(EntryActionType type, bool requireVerification = false, bool daily = false,
        int entries = 3, string targetUrl = "default", Campaign campaign = null)
    {
        var entry = new CampaignEntry
        {
            CampaignId = (campaign ?? _campaign).CampaignId,
            EntryType = (int)type,
            Title = "Tarefa de Instagram",
            Entries = entries,
            Daily = daily,
            RequireVerification = requireVerification,
            TargetUrl = targetUrl == "default" ? DefaultTarget(type) : targetUrl,
            EntryLabel = type == EntryActionType.InstagramPublishPost ? "#marca" : null,
            MinMentions = type == EntryActionType.InstagramTagFriends ? 2 : null
        };
        _context.CampaignEntries.Add(entry);
        _context.SaveChanges();
        return entry;
    }

    private void AddRow(Client client, CampaignEntry entry, int status, DateTime? completedAt = null)
    {
        _context.ClientEntries.Add(new ClientEntry
        {
            ClientId = client.ClientId,
            EntryId = entry.EntryId,
            Status = status,
            CompletedAt = completedAt ?? _clock.NowUnspecified,
            EntriesEarned = status == ClientEntryStatus.APPROVED ? entry.Entries : 0
        });
        _context.SaveChanges();
    }

    /// <summary>Sets the clock to a São Paulo local time (UTC-3).</summary>
    private void SetLocalNow(int year, int month, int day, int hour, int minute)
    {
        var target = new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.FromHours(-3));
        _clock.Advance(target - _clock.GetUtcNow());
    }

    private int CompletionsOf(Client client, CampaignEntry entry) =>
        _context.ClientEntries.Count(c => c.ClientId == client.ClientId && c.EntryId == entry.EntryId);

    private int ReloadTotal(Client client)
    {
        _context.Entry(client).Reload();
        return client.TotalEntries;
    }

    private static void AssertRefused(EntryCompletionResult result, string code)
    {
        Assert.False(result.Sucesso);
        Assert.Equal(code, result.Code);
        Assert.False(string.IsNullOrWhiteSpace(result.Mensagem));
        Assert.Null(result.EntriesEarned);
        Assert.Null(result.TotalEntries);
    }

    public static IEnumerable<object[]> InstagramTypes() =>
        EntryActionTypes.InstagramTypes.Select(t => new object[] { t });

    public static IEnumerable<object[]> InstagramTypesWithBothFlags() =>
        EntryActionTypes.InstagramTypes.SelectMany(t => new[]
        {
            new object[] { t, false },
            new object[] { t, true }
        });

    public static IEnumerable<object[]> OnceOnlyTypes() => new[]
    {
        new object[] { EntryActionType.InstagramFollow },
        new object[] { EntryActionType.InstagramLike },
        new object[] { EntryActionType.InstagramComment },
        new object[] { EntryActionType.InstagramTagFriends }
    };

    // ---------- honor system (every Instagram action) ----------

    [Theory]
    [MemberData(nameof(InstagramTypesWithBothFlags))]
    public void Complete_ShouldCreditPointsImmediatelyAndIgnoreEntryValue(EntryActionType type, bool requireVerification)
    {
        // require_verification = true only exists in legacy rows: it no longer changes anything.
        var entry = AddEntry(type, requireVerification: requireVerification, entries: 4);

        var result = _sut.Complete(TokenA, entry.EntryId, "qualquer coisa");

        Assert.True(result.Sucesso, result.Code);
        Assert.Equal(4, result.EntriesEarned);
        Assert.Equal(4, result.TotalEntries);
        var row = _context.ClientEntries.Single(c => c.ClientId == _clientA.ClientId);
        Assert.Equal(ClientEntryStatus.APPROVED, row.Status);
        Assert.Equal(4, row.EntriesEarned);
        Assert.Null(row.EntryValue);
        Assert.Null(row.FileKey);
        Assert.Equal(4, ReloadTotal(_clientA));
    }

    [Fact]
    public void Complete_ShouldCreditPublishPostImmediately()
    {
        var entry = AddEntry(EntryActionType.InstagramPublishPost, entries: 10);

        var result = _sut.Complete(TokenA, entry.EntryId, null);

        Assert.True(result.Sucesso, result.Code);
        Assert.Equal(10, result.EntriesEarned);
        Assert.Equal(10, ReloadTotal(_clientA));
    }

    [Fact]
    public void Complete_ShouldCreditTagFriendsSavedWithRequireVerification_ThenRefuseSecondCompletion()
    {
        var entry = AddEntry(EntryActionType.InstagramTagFriends, requireVerification: true, entries: 3);

        var result = _sut.Complete(TokenA, entry.EntryId, null);

        Assert.True(result.Sucesso, result.Code);
        Assert.Equal(3, result.EntriesEarned);
        AssertRefused(_sut.Complete(TokenA, entry.EntryId, null), EntryCompletionCodes.ALREADY_COMPLETED);
        Assert.Equal(1, CompletionsOf(_clientA, entry));
    }

    [Theory]
    [MemberData(nameof(InstagramTypes))]
    public void Complete_ShouldReturnAlreadyCompleted_WhenEntryIsNotDaily(EntryActionType type)
    {
        var entry = AddEntry(type);
        Assert.True(_sut.Complete(TokenA, entry.EntryId, null).Sucesso);

        AssertRefused(_sut.Complete(TokenA, entry.EntryId, null), EntryCompletionCodes.ALREADY_COMPLETED);

        SetLocalNow(2026, 12, 2, 9, 0);
        AssertRefused(_sut.Complete(TokenA, entry.EntryId, null), EntryCompletionCodes.ALREADY_COMPLETED);
        Assert.Equal(1, CompletionsOf(_clientA, entry));
        Assert.Equal(3, ReloadTotal(_clientA));
    }

    [Theory]
    [MemberData(nameof(OnceOnlyTypes))]
    public void Complete_ShouldTreatOnceOnlyTypesAsOnce_EvenIfRowIsFlaggedDaily(EntryActionType type)
    {
        var entry = AddEntry(type, daily: true);
        Assert.True(_sut.Complete(TokenA, entry.EntryId, null).Sucesso);

        SetLocalNow(2026, 12, 2, 9, 0);
        AssertRefused(_sut.Complete(TokenA, entry.EntryId, null), EntryCompletionCodes.ALREADY_COMPLETED);
    }

    [Fact]
    public void Complete_ShouldBeIndependentPerParticipant()
    {
        var entry = AddEntry(EntryActionType.InstagramLike);

        Assert.True(_sut.Complete(TokenA, entry.EntryId, null).Sucesso);
        Assert.True(_sut.Complete(TokenB, entry.EntryId, null).Sucesso);
    }

    [Theory]
    [InlineData(EntryActionType.InstagramVisitProfile)]
    [InlineData(EntryActionType.InstagramShare)]
    [InlineData(EntryActionType.InstagramPublishPost)]
    public void Complete_ShouldAllowOncePerCalendarDay_WhenVisitShareOrPublishIsDaily(EntryActionType type)
    {
        var entry = AddEntry(type, daily: true, entries: 2);

        Assert.True(_sut.Complete(TokenA, entry.EntryId, null).Sucesso);
        // Same local day, late night: still today in São Paulo (02:59 UTC of the next day).
        SetLocalNow(2026, 12, 1, 23, 59);
        AssertRefused(_sut.Complete(TokenA, entry.EntryId, null), EntryCompletionCodes.ALREADY_COMPLETED_TODAY);

        SetLocalNow(2026, 12, 2, 0, 1);
        var tomorrow = _sut.Complete(TokenA, entry.EntryId, null);

        Assert.True(tomorrow.Sucesso, tomorrow.Code);
        Assert.Equal(4, tomorrow.TotalEntries);
        Assert.Equal(2, CompletionsOf(_clientA, entry));
    }

    [Fact]
    public void Complete_ShouldReturnEntryTypeUnavailable_WhenInstagramTargetIsMissing()
    {
        var follow = AddEntry(EntryActionType.InstagramFollow, targetUrl: null);
        var like = AddEntry(EntryActionType.InstagramLike, targetUrl: " ");

        AssertRefused(_sut.Complete(TokenA, follow.EntryId, null), EntryCompletionCodes.ENTRY_TYPE_UNAVAILABLE);
        AssertRefused(_sut.Complete(TokenA, like.EntryId, null), EntryCompletionCodes.ENTRY_TYPE_UNAVAILABLE);
    }

    [Fact]
    public void IsCompletable_ShouldAcceptPublishPostWithoutTarget()
    {
        // 57 has an optional profile (hashtags only is valid).
        var entry = AddEntry(EntryActionType.InstagramPublishPost, targetUrl: null);

        Assert.True(EntryCompletionService.IsCompletable(entry));
    }

    [Fact]
    public void Complete_ShouldApplyGeneralRules_WhenCampaignIsClosed()
    {
        var entry = AddEntry(EntryActionType.InstagramPublishPost, requireVerification: true);
        _campaign.Status = 4;
        _context.SaveChanges();

        AssertRefused(_sut.Complete(TokenA, entry.EntryId, null), EntryCompletionCodes.CAMPAIGN_CLOSED);
    }

    [Fact]
    public void Complete_ShouldRequireMandatoryFirst_ThenUnlock()
    {
        var mandatory = AddEntry(EntryActionType.InstagramFollow, entries: 2);
        mandatory.Mandatory = true;
        var locked = AddEntry(EntryActionType.InstagramLike);
        locked.UnlockAfterPoints = 2;
        _context.SaveChanges();

        AssertRefused(_sut.Complete(TokenA, locked.EntryId, null), EntryCompletionCodes.MANDATORY_PENDING);

        Assert.True(_sut.Complete(TokenA, mandatory.EntryId, null).Sucesso);
        Assert.True(_sut.Complete(TokenA, locked.EntryId, null).Sucesso);
    }

    // ---------- legacy follow (FR-007, SC-002) ----------

    [Fact]
    public void Complete_ShouldTreatLegacyDailyFollowAsOnceOnly_AndKeepPreviousPoints()
    {
        // A follow entry still flagged daily (row not migrated) completed yesterday by A.
        var entry = AddEntry(EntryActionType.InstagramFollow, daily: true, entries: 1);
        AddRow(_clientA, entry, ClientEntryStatus.APPROVED, new DateTime(2026, 11, 30, 15, 0, 0));
        _clientA.TotalEntries = 1;
        _context.SaveChanges();

        AssertRefused(_sut.Complete(TokenA, entry.EntryId, null), EntryCompletionCodes.ALREADY_COMPLETED);

        Assert.Equal(1, CompletionsOf(_clientA, entry));
        Assert.Equal(1, ReloadTotal(_clientA));
        // A participant who never completed it still can, once.
        Assert.True(_sut.Complete(TokenB, entry.EntryId, null).Sucesso);
    }

    [Fact]
    public void Migration_ShouldAddMinMentions_TurnOffDailyFollowAndVerification_WithoutTouchingCompletions()
    {
        var operations = new InstagramEntryMethods().UpOperations;

        var sql = operations.OfType<SqlOperation>().Select(o => o.Sql).ToList();
        Assert.Equal(2, sql.Count);
        Assert.Contains(sql, s => System.Text.RegularExpressions.Regex.IsMatch(s,
            @"(?i)^\s*UPDATE\s+campaign_entries\s+SET\s+daily\s*=\s*false\s+WHERE\s+entry_type\s*=\s*2\b"));
        Assert.Contains(sql, s => System.Text.RegularExpressions.Regex.IsMatch(s,
            @"(?i)^\s*UPDATE\s+campaign_entries\s+SET\s+require_verification\s*=\s*false\s+WHERE\s+entry_type\s+IN\s*\(\s*2\s*,\s*52\s*,\s*53\s*,\s*54\s*,\s*55\s*,\s*56\s*,\s*57\s*\)"));

        // Points already earned are preserved: nothing touches client_entries nor drops data.
        Assert.DoesNotContain(sql, s => s.Contains("client_entries", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(operations, o => o is DropColumnOperation or DropTableOperation or DeleteDataOperation);

        var column = Assert.Single(operations.OfType<AddColumnOperation>());
        Assert.Equal("campaign_entries.min_mentions", $"{column.Table}.{column.Name}");
        Assert.Empty(operations.OfType<CreateIndexOperation>());
    }

    // ---------- stats (FR-012, research R9) ----------

    [Fact]
    public void ListByCampaign_ShouldReturnStatsPerEntry()
    {
        var follow = AddEntry(EntryActionType.InstagramFollow);
        var share = AddEntry(EntryActionType.InstagramShare, daily: true);
        var untouched = AddEntry(EntryActionType.InstagramLike);
        var foreign = AddEntry(EntryActionType.InstagramLike, campaign: _otherCampaign);

        AddRow(_clientA, follow, ClientEntryStatus.APPROVED);
        AddRow(_clientB, follow, ClientEntryStatus.PENDING);
        AddRow(_clientB, follow, ClientEntryStatus.REJECTED);
        AddRow(_clientA, follow, ClientEntryStatus.REJECTED);
        AddRow(_clientA, share, ClientEntryStatus.APPROVED, new DateTime(2026, 11, 29, 15, 0, 0));
        AddRow(_clientA, share, ClientEntryStatus.APPROVED, new DateTime(2026, 11, 30, 15, 0, 0));
        AddRow(_clientB, foreign, ClientEntryStatus.APPROVED);

        var list = _entryService.ListByCampaign(_campaign.CampaignId, Owner);

        var followStats = list.Single(e => e.EntryId == follow.EntryId).Stats;
        Assert.Equal(1, followStats.Approved);
        Assert.Equal(1, followStats.Pending);
        Assert.Equal(2, followStats.Rejected);

        var shareStats = list.Single(e => e.EntryId == share.EntryId).Stats;
        Assert.Equal(2, shareStats.Approved); // one row per day
        Assert.Equal(0, shareStats.Pending);

        var none = list.Single(e => e.EntryId == untouched.EntryId).Stats;
        Assert.NotNull(none);
        Assert.Equal(0, none.Approved + none.Pending + none.Rejected);
        Assert.DoesNotContain(list, e => e.EntryId == foreign.EntryId);
    }

    [Fact]
    public void ListByCampaign_ShouldThrowNotFound_WhenCampaignBelongsToAnotherOwner()
    {
        Assert.Throws<NotFoundException>(() => _entryService.ListByCampaign(_campaign.CampaignId, 999));
    }

    [Fact]
    public void ListByCampaign_ShouldExposeMinMentions()
    {
        var tag = AddEntry(EntryActionType.InstagramTagFriends);

        var dto = _entryService.ListByCampaign(_campaign.CampaignId, Owner).Single(e => e.EntryId == tag.EntryId);

        Assert.Equal(2, dto.MinMentions);
        Assert.False(dto.RequireVerification);
    }
}

/// <summary>
/// T014 (feature 011, research R3/R4, T010) — normalization done by <see cref="CampaignEntryService"/>
/// before saving an Instagram entry: one stored form for the profile/post (contract §1 answer),
/// hashtags with single spaces, <c>minMentions</c> only for tag friends (any other type: silently null,
/// accepted deviation) and the validator messages surfacing as HTTP 400 errors. Mocked repositories.
/// </summary>
public class CampaignEntryServiceInstagramTests
{
    private const long Owner = 1;
    private const long CampaignId = 100;

    private readonly Mock<ICampaignEntryRepository<CampaignEntry>> _entryRepo = new();
    private readonly Mock<ICampaignRepository<Campaign>> _campaignRepo = new();
    private readonly CampaignEntryService _sut;

    public CampaignEntryServiceInstagramTests()
    {
        _campaignRepo.Setup(r => r.GetById(CampaignId))
            .Returns(new Campaign { CampaignId = CampaignId, UserId = Owner, Title = "Campanha", Slug = "campanha" });
        _entryRepo.Setup(r => r.Insert(It.IsAny<CampaignEntry>())).Returns<CampaignEntry>(e => e);
        _entryRepo.Setup(r => r.Update(It.IsAny<CampaignEntry>())).Returns<CampaignEntry>(e => e);
        _entryRepo.Setup(r => r.ListEntries(CampaignId)).Returns(new List<CampaignEntry>());
        _sut = new CampaignEntryService(_entryRepo.Object, _campaignRepo.Object, new CampaignEntryValidator(), TestPlans.Unlimited());
    }

    private static CampaignEntryDefinitionInfo Dto(EntryActionType type, Action<CampaignEntryDefinitionInfo> change = null)
    {
        var dto = new CampaignEntryDefinitionInfo
        {
            CampaignId = CampaignId,
            EntryType = (int)type,
            Title = "Tarefa",
            Entries = 3
        };
        change?.Invoke(dto);
        return dto;
    }

    [Theory]
    [InlineData("@Marca")]
    [InlineData("marca")]
    [InlineData("https://instagram.com/marca/")]
    [InlineData("https://www.instagram.com/Marca?hl=pt")]
    public void Insert_ShouldStoreNormalizedProfile_WhenFollow(string target)
    {
        var saved = _sut.Insert(Dto(EntryActionType.InstagramFollow, d => d.TargetUrl = target), Owner);

        Assert.Equal("https://www.instagram.com/marca/", saved.TargetUrl);
        _entryRepo.Verify(r => r.Insert(It.Is<CampaignEntry>(e => e.TargetUrl == "https://www.instagram.com/marca/")), Times.Once);
    }

    [Fact]
    public void Insert_ShouldStoreNormalizedPost_WhenTagFriends()
    {
        // contracts/api.md §1 example.
        var saved = _sut.Insert(Dto(EntryActionType.InstagramTagFriends, d =>
        {
            d.TargetUrl = "https://www.instagram.com/p/C1a2B3c4D5e/?igsh=xyz";
            d.MinMentions = 2;
            d.RequireVerification = true;
        }), Owner);

        Assert.Equal("https://www.instagram.com/p/C1a2B3c4D5e/", saved.TargetUrl);
        Assert.Equal(2, saved.MinMentions);
        Assert.False(saved.RequireVerification);
        _entryRepo.Verify(r => r.Insert(It.Is<CampaignEntry>(e => e.MinMentions == 2 && !e.RequireVerification)), Times.Once);
    }

    public static IEnumerable<object[]> InstagramTypes() =>
        EntryActionTypes.InstagramTypes.Select(t => new object[] { t });

    private static void FillRequired(CampaignEntryDefinitionInfo d)
    {
        d.TargetUrl = EntryActionTypes.IsInstagramPost(d.EntryType) ? "https://www.instagram.com/p/C1a2B3c4D5e/" : "@marca";
        if (d.EntryType == (int)EntryActionType.InstagramTagFriends)
            d.MinMentions = 2;
        if (d.EntryType == (int)EntryActionType.InstagramPublishPost)
            d.EntryLabel = "#marca";
    }

    [Theory]
    [MemberData(nameof(InstagramTypes))]
    public void Insert_ShouldForceRequireVerificationFalse_ForInstagramTypes(EntryActionType type)
    {
        var saved = _sut.Insert(Dto(type, d => { FillRequired(d); d.RequireVerification = true; }), Owner);

        Assert.False(saved.RequireVerification);
        _entryRepo.Verify(r => r.Insert(It.Is<CampaignEntry>(e => !e.RequireVerification)), Times.Once);
    }

    [Theory]
    [MemberData(nameof(InstagramTypes))]
    public void Update_ShouldForceRequireVerificationFalse_ForInstagramTypes(EntryActionType type)
    {
        _entryRepo.Setup(r => r.GetById(55)).Returns(new CampaignEntry { EntryId = 55, CampaignId = CampaignId, EntryType = (int)type });

        var saved = _sut.Update(Dto(type, d => { d.EntryId = 55; FillRequired(d); d.RequireVerification = true; }), Owner);

        Assert.False(saved.RequireVerification);
        _entryRepo.Verify(r => r.Update(It.Is<CampaignEntry>(e => e.EntryId == 55 && !e.RequireVerification)), Times.Once);
    }

    [Fact]
    public void Insert_ShouldKeepRequireVerification_ForNonInstagramTypes()
    {
        var saved = _sut.Insert(Dto(EntryActionType.VisitPage, d =>
        {
            d.TargetUrl = "https://example.com";
            d.RequireVerification = true;
        }), Owner);

        Assert.True(saved.RequireVerification);
    }

    [Fact]
    public void Insert_ShouldStoreNormalizedReel_WhenShare()
    {
        var saved = _sut.Insert(Dto(EntryActionType.InstagramShare, d => d.TargetUrl = "instagram.com/marca/reel/Abc_12-xY?x=1"), Owner);

        Assert.Equal("https://www.instagram.com/reel/Abc_12-xY/", saved.TargetUrl);
    }

    [Fact]
    public void Insert_ShouldNormalizeHashtagsAndOptionalProfile_WhenPublishPost()
    {
        var saved = _sut.Insert(Dto(EntryActionType.InstagramPublishPost, d =>
        {
            d.EntryLabel = "  #marca    #promo ";
            d.TargetUrl = "@Marca";
            d.RequireVerification = true;
            d.Daily = true;
        }), Owner);

        Assert.Equal("#marca #promo", saved.EntryLabel);
        Assert.Equal("https://www.instagram.com/marca/", saved.TargetUrl);
        Assert.True(saved.Daily);
    }

    [Theory]
    [InlineData(EntryActionType.InstagramLike)]
    [InlineData(EntryActionType.InstagramFollow)]
    public void Insert_ShouldDropMinMentions_WhenTypeIsNotTagFriends(EntryActionType type)
    {
        // Accepted deviation: through the service the value is silently nulled (the validator alone refuses it).
        var saved = _sut.Insert(Dto(type, d =>
        {
            d.TargetUrl = type == EntryActionType.InstagramFollow ? "@marca" : "https://www.instagram.com/p/C1a2B3c4D5e/";
            d.MinMentions = 3;
        }), Owner);

        Assert.Null(saved.MinMentions);
        _entryRepo.Verify(r => r.Insert(It.Is<CampaignEntry>(e => e.MinMentions == null)), Times.Once);
    }

    [Theory]
    [InlineData(EntryActionType.InstagramFollow, "@marca")]
    [InlineData(EntryActionType.InstagramLike, "https://www.instagram.com/p/C1a2B3c4D5e/")]
    [InlineData(EntryActionType.InstagramComment, "https://www.instagram.com/p/C1a2B3c4D5e/")]
    public void Insert_ShouldRefuseDaily_WhenActionIsOnceOnly(EntryActionType type, string target)
    {
        var ex = Assert.Throws<DomainValidationException>(() =>
            _sut.Insert(Dto(type, d => { d.TargetUrl = target; d.Daily = true; }), Owner));

        Assert.Contains(CampaignEntryValidator.INSTAGRAM_DAILY_NOT_ALLOWED, ex.Errors);
        _entryRepo.Verify(r => r.Insert(It.IsAny<CampaignEntry>()), Times.Never);
    }

    [Fact]
    public void Insert_ShouldRefuseNonInstagramLink_WhenFollow()
    {
        var ex = Assert.Throws<DomainValidationException>(() =>
            _sut.Insert(Dto(EntryActionType.InstagramFollow, d => d.TargetUrl = "https://facebook.com/marca"), Owner));

        Assert.Equal(new[] { CampaignEntryValidator.INSTAGRAM_PROFILE_INVALID }, ex.Errors);
    }

    [Fact]
    public void Insert_ShouldRefuseTagFriendsWithoutMinMentions()
    {
        var ex = Assert.Throws<DomainValidationException>(() =>
            _sut.Insert(Dto(EntryActionType.InstagramTagFriends, d => d.TargetUrl = "https://www.instagram.com/p/C1a2B3c4D5e/"), Owner));

        Assert.Equal(new[] { CampaignEntryValidator.MIN_MENTIONS_RANGE }, ex.Errors);
    }

    [Fact]
    public void Insert_ShouldAllowMandatoryInstagramEntry()
    {
        var saved = _sut.Insert(Dto(EntryActionType.InstagramComment, d =>
        {
            d.TargetUrl = "https://www.instagram.com/p/C1a2B3c4D5e/";
            d.EntryLabel = "eu quero";
            d.RequireVerification = true;
            d.Mandatory = true;
        }), Owner);

        Assert.True(saved.Mandatory);
        Assert.Equal("eu quero", saved.EntryLabel);
    }
}
