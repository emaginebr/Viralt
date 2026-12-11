using Microsoft.EntityFrameworkCore;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.Domain.Utils;
using Viralt.DTO.Campaign;
using Viralt.Infra.Context;
using Viralt.Infra.Repository;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T032 — rules of <c>complete-entry</c> (contracts/entry-methods-api.md §4, research R5–R7): one case
/// per refusal <c>code</c>, success crediting the total, daily entries by calendar day in the campaign
/// time zone and the 1:N completions. Real repositories over an in-memory <see cref="ViraltContext"/>.
/// </summary>
public class EntryCompletionServiceTests : IDisposable
{
    private const string TokenA = "secret-token-a";
    private const string TokenB = "secret-token-b";
    private const string TokenOther = "secret-token-other";
    private const string SaoPaulo = "America/Sao_Paulo";

    // 2026-12-01 14:00 UTC = 11:00 in São Paulo (UTC-3, no DST).
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 14, 0, 0, TimeSpan.Zero);

    private readonly ViraltContext _context;
    private readonly FixedTimeProvider _clock = new(Now);
    private readonly EntryCompletionService _sut;

    private readonly Campaign _campaign;
    private readonly Campaign _otherCampaign;
    private readonly Client _clientA;
    private readonly Client _clientB;

    public EntryCompletionServiceTests()
    {
        var options = new DbContextOptionsBuilder<ViraltContext>()
            .UseInMemoryDatabase($"entry-completion-{Guid.NewGuid():N}")
            .Options;
        _context = new ViraltContext(options);

        _campaign = new Campaign { UserId = 1, Title = "Campanha", Slug = "campanha", Status = 2, IsPublished = true, Timezone = SaoPaulo };
        _otherCampaign = new Campaign { UserId = 2, Title = "Outra", Slug = "outra", Status = 2, IsPublished = true, Timezone = SaoPaulo };
        _context.Campaigns.AddRange(_campaign, _otherCampaign);
        _context.SaveChanges();

        _clientA = NewClient(_campaign, TokenA, "REFAAAAAAAAA", "ana@example.com");
        _clientB = NewClient(_campaign, TokenB, "REFBBBBBBBBB", "bruno@example.com");
        NewClient(_otherCampaign, TokenOther, "REFOOOOOOOOO", "outro@example.com");
        _context.SaveChanges();

        var clientRepository = new ClientRepository(_context);
        var entryRepository = new CampaignEntryRepository(_context);
        _sut = new EntryCompletionService(
            clientRepository,
            entryRepository,
            new CampaignRepository(_context),
            new ClientEntryRepository(_context),
            _clock);
    }

    public void Dispose() => _context.Dispose();

    // ---------- helpers ----------

    private Client NewClient(Campaign campaign, string token, string referralToken, string email)
    {
        var client = new Client
        {
            CampaignId = campaign.CampaignId,
            Token = token,
            ReferralToken = referralToken,
            Name = email,
            Email = email,
            CreatedAt = new DateTime(2026, 11, 1)
        };
        _context.Clients.Add(client);
        return client;
    }

    private CampaignEntry AddEntry(
        Campaign campaign = null,
        int entries = 3,
        bool daily = false,
        bool mandatory = false,
        int unlockAfterPoints = 0,
        EntryActionType type = EntryActionType.VisitPage,
        string targetUrl = "https://exemplo.com",
        string entryValue = null)
    {
        var entry = new CampaignEntry
        {
            CampaignId = (campaign ?? _campaign).CampaignId,
            EntryType = (int)type,
            Title = "Visite nosso site",
            Entries = entries,
            Daily = daily,
            Mandatory = mandatory,
            UnlockAfterPoints = unlockAfterPoints,
            TargetUrl = targetUrl,
            EntryValue = entryValue
        };
        _context.CampaignEntries.Add(entry);
        _context.SaveChanges();
        return entry;
    }

    private void AddCompletion(Client client, CampaignEntry entry, DateTime completedAtUtc)
    {
        _context.ClientEntries.Add(new ClientEntry
        {
            ClientId = client.ClientId,
            EntryId = entry.EntryId,
            Status = 1,
            CompletedAt = completedAtUtc,
            EntriesEarned = entry.Entries
        });
        _context.SaveChanges();
    }

    private void SetTotal(Client client, int total)
    {
        client.TotalEntries = total;
        _context.SaveChanges();
    }

    private void SetCampaign(Action<Campaign> change)
    {
        change(_campaign);
        _context.SaveChanges();
    }

    /// <summary>Sets the clock to a São Paulo local time (UTC-3).</summary>
    private void SetLocalNow(int year, int month, int day, int hour, int minute)
    {
        var target = new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.FromHours(-3));
        _clock.Advance(target - _clock.GetUtcNow());
    }

    /// <summary>UTC wall clock (as stored) of a São Paulo local time.</summary>
    private static DateTime LocalToUtc(int year, int month, int day, int hour, int minute) =>
        new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.FromHours(-3)).UtcDateTime.ToUnspecified();

    private int CompletionsOf(Client client) => _context.ClientEntries.Count(c => c.ClientId == client.ClientId);

    private static void AssertRefused(EntryCompletionResult result, string code)
    {
        Assert.False(result.Sucesso);
        Assert.Equal(code, result.Code);
        Assert.False(string.IsNullOrWhiteSpace(result.Mensagem));
        Assert.Null(result.EntriesEarned);
        Assert.Null(result.TotalEntries);
        Assert.Null(result.CompletedAt);
    }

    // ---------- refusal codes ----------

    [Fact]
    public void InvalidRequest_ShouldReturnInvalidRequestCode_WhenBodyIsEmpty()
    {
        var result = EntryCompletionService.InvalidRequest();

        AssertRefused(result, EntryCompletionCodes.INVALID_REQUEST);
        Assert.Null(result.PointsMissing);
    }

    [Theory]
    [InlineData("nao-existe")]
    [InlineData("REFAAAAAAAAA")] // public referral_token of A is never accepted
    [InlineData("")]
    [InlineData(null)]
    public void Complete_ShouldReturnClientNotFound_WhenTokenIsNotASecretToken(string token)
    {
        var entry = AddEntry();

        var result = _sut.Complete(token, entry.EntryId, null);

        AssertRefused(result, EntryCompletionCodes.CLIENT_NOT_FOUND);
        Assert.Empty(_context.ClientEntries);
        Assert.Equal(0, _clientA.TotalEntries);
    }

    [Fact]
    public void Complete_ShouldReturnEntryNotFound_WhenEntryDoesNotExist()
    {
        var result = _sut.Complete(TokenA, 987654, null);

        AssertRefused(result, EntryCompletionCodes.ENTRY_NOT_FOUND);
    }

    [Fact]
    public void Complete_ShouldReturnEntryNotFound_WhenEntryBelongsToAnotherCampaign()
    {
        var entryOfOther = AddEntry(_otherCampaign);

        var result = _sut.Complete(TokenA, entryOfOther.EntryId, null);

        AssertRefused(result, EntryCompletionCodes.ENTRY_NOT_FOUND);
        Assert.Equal(0, CompletionsOf(_clientA));
    }

    [Fact]
    public void Complete_ShouldReturnCampaignClosed_WhenCampaignIsNotPublished()
    {
        var entry = AddEntry();
        SetCampaign(c => c.IsPublished = false);

        AssertRefused(_sut.Complete(TokenA, entry.EntryId, null), EntryCompletionCodes.CAMPAIGN_CLOSED);
    }

    [Fact]
    public void Complete_ShouldReturnCampaignClosed_WhenBeforeStartTime()
    {
        var entry = AddEntry();
        SetCampaign(c => c.StartTime = _clock.NowUnspecified.AddMinutes(1));

        AssertRefused(_sut.Complete(TokenA, entry.EntryId, null), EntryCompletionCodes.CAMPAIGN_CLOSED);
    }

    [Fact]
    public void Complete_ShouldReturnCampaignClosed_WhenAfterEndTime()
    {
        var entry = AddEntry();
        SetCampaign(c => c.EndTime = _clock.NowUnspecified.AddMinutes(-1));

        AssertRefused(_sut.Complete(TokenA, entry.EntryId, null), EntryCompletionCodes.CAMPAIGN_CLOSED);
    }

    [Theory]
    [InlineData(3)] // ended
    [InlineData(4)] // paused
    [InlineData(5)] // archived
    public void Complete_ShouldReturnCampaignClosed_WhenStatusIsClosed(int status)
    {
        var entry = AddEntry();
        SetCampaign(c => c.Status = status);

        AssertRefused(_sut.Complete(TokenA, entry.EntryId, null), EntryCompletionCodes.CAMPAIGN_CLOSED);
        Assert.Empty(_context.ClientEntries);
    }

    [Fact]
    public void Complete_ShouldSucceed_WhenNowIsInsideStartAndEndTime()
    {
        var entry = AddEntry();
        SetCampaign(c =>
        {
            c.StartTime = _clock.NowUnspecified.AddDays(-1);
            c.EndTime = _clock.NowUnspecified.AddDays(1);
        });

        Assert.True(_sut.Complete(TokenA, entry.EntryId, null).Sucesso);
    }

    [Fact]
    public void Complete_ShouldReturnEntryTypeUnavailable_WhenTypeIsNotEnabled()
    {
        var entry = AddEntry(type: EntryActionType.ShopifyPurchase); // level 4 (feature 009: level 3 is enabled)

        AssertRefused(_sut.Complete(TokenA, entry.EntryId, null), EntryCompletionCodes.ENTRY_TYPE_UNAVAILABLE);
    }

    [Fact]
    public void Complete_ShouldReturnMandatoryPending_WhenMandatoryEntryIsNotCompleted()
    {
        AddEntry(mandatory: true);
        var optional = AddEntry();

        AssertRefused(_sut.Complete(TokenA, optional.EntryId, null), EntryCompletionCodes.MANDATORY_PENDING);
    }

    [Fact]
    public void Complete_ShouldAllowMandatoryEntry_WhenAnotherMandatoryIsPending()
    {
        AddEntry(mandatory: true);
        var second = AddEntry(mandatory: true);

        Assert.True(_sut.Complete(TokenA, second.EntryId, null).Sucesso);
    }

    [Fact]
    public void Complete_ShouldAllowOptionalEntry_WhenEveryMandatoryIsCompleted()
    {
        var mandatory = AddEntry(mandatory: true, entries: 2);
        var optional = AddEntry();

        Assert.True(_sut.Complete(TokenA, mandatory.EntryId, null).Sucesso);
        Assert.True(_sut.Complete(TokenA, optional.EntryId, null).Sucesso);
    }

    [Fact]
    public void Complete_ShouldNotBlock_WhenPendingMandatoryEntryHasDisabledType()
    {
        AddEntry(mandatory: true, type: EntryActionType.ShopifyPurchase); // level 4 (feature 009: level 3 is enabled)
        var optional = AddEntry();

        Assert.True(_sut.Complete(TokenA, optional.EntryId, null).Sucesso);
    }

    [Fact]
    public void Complete_ShouldReturnLockedWithPointsMissing_WhenTotalIsBelowUnlock()
    {
        SetTotal(_clientA, 1);
        var entry = AddEntry(unlockAfterPoints: 4);

        var result = _sut.Complete(TokenA, entry.EntryId, null);

        Assert.False(result.Sucesso);
        Assert.Equal(EntryCompletionCodes.LOCKED, result.Code);
        Assert.Equal(3, result.PointsMissing);
        Assert.Empty(_context.ClientEntries);
    }

    [Fact]
    public void Complete_ShouldSucceed_WhenTotalEqualsUnlock()
    {
        SetTotal(_clientA, 4);
        var entry = AddEntry(unlockAfterPoints: 4, entries: 5);

        var result = _sut.Complete(TokenA, entry.EntryId, null);

        Assert.True(result.Sucesso);
        Assert.Equal(9, result.TotalEntries);
    }

    [Fact]
    public void Complete_ShouldReturnAlreadyCompleted_WhenNonDailyEntryWasCompleted()
    {
        var entry = AddEntry();
        Assert.True(_sut.Complete(TokenA, entry.EntryId, null).Sucesso);

        var second = _sut.Complete(TokenA, entry.EntryId, null);

        AssertRefused(second, EntryCompletionCodes.ALREADY_COMPLETED);
        Assert.Equal(1, CompletionsOf(_clientA));
        Assert.Equal(3, _context.Clients.Single(c => c.ClientId == _clientA.ClientId).TotalEntries);
    }

    [Fact]
    public void Complete_ShouldReturnAlreadyCompletedToday_WhenDailyEntryWasCompletedToday()
    {
        var entry = AddEntry(daily: true, entries: 1);
        Assert.True(_sut.Complete(TokenA, entry.EntryId, null).Sucesso);

        AssertRefused(_sut.Complete(TokenA, entry.EntryId, null), EntryCompletionCodes.ALREADY_COMPLETED_TODAY);
        Assert.Equal(1, CompletionsOf(_clientA));
    }

    // ---------- success ----------

    [Fact]
    public void Complete_ShouldPersistCompletionAndAddPointsToTotal_WhenAllowed()
    {
        SetTotal(_clientA, 5);
        var entry = AddEntry(entries: 3);

        var result = _sut.Complete(TokenA, entry.EntryId, "valor");

        Assert.True(result.Sucesso);
        Assert.Null(result.Code);
        Assert.Equal(3, result.EntriesEarned);
        Assert.Equal(8, result.TotalEntries);
        Assert.Equal(_clock.NowUnspecified, result.CompletedAt);

        var completion = Assert.Single(_context.ClientEntries);
        Assert.Equal(_clientA.ClientId, completion.ClientId);
        Assert.Equal(entry.EntryId, completion.EntryId);
        Assert.Equal(3, completion.EntriesEarned);
        // Link actions (honor system) ignore entryValue (feature 008): only types 7, 8 and 22 store it.
        Assert.Null(completion.EntryValue);
        Assert.Equal(_clock.NowUnspecified, completion.CompletedAt);
        Assert.Equal(DateTimeKind.Unspecified, completion.CompletedAt.Kind);

        _context.Entry(_clientA).Reload();
        Assert.Equal(8, _clientA.TotalEntries);
    }

    [Fact]
    public void Complete_ShouldCreditEachParticipant_WhenTwoParticipantsCompleteSameEntry()
    {
        SetTotal(_clientB, 10);
        var entry = AddEntry(entries: 2);

        var a = _sut.Complete(TokenA, entry.EntryId, null);
        var b = _sut.Complete(TokenB, entry.EntryId, null);

        Assert.True(a.Sucesso);
        Assert.True(b.Sucesso);
        Assert.Equal(2, a.TotalEntries);
        Assert.Equal(12, b.TotalEntries);
        Assert.Equal(2, _context.ClientEntries.Count(c => c.EntryId == entry.EntryId));
        Assert.Equal(1, CompletionsOf(_clientA));
        Assert.Equal(1, CompletionsOf(_clientB));
    }

    // ---------- daily: calendar day in the campaign time zone ----------

    [Fact]
    public void Complete_ShouldRefuseDaily_WhenSameLocalDayEvenIfUtcDayChanged()
    {
        // 00:01 and 23:59 local on 2026-12-01 are on different UTC days (03:01 Dec 1 / 02:59 Dec 2).
        var entry = AddEntry(daily: true, entries: 1);
        AddCompletion(_clientA, entry, LocalToUtc(2026, 12, 1, 0, 1));
        SetLocalNow(2026, 12, 1, 23, 59);

        AssertRefused(_sut.Complete(TokenA, entry.EntryId, null), EntryCompletionCodes.ALREADY_COMPLETED_TODAY);
    }

    [Fact]
    public void Complete_ShouldAcceptDaily_WhenLocalDayChangesFrom2359To0001()
    {
        // 23:59 local Dec 1 and 00:01 local Dec 2 are both on UTC Dec 2 (02:59 / 03:01).
        var entry = AddEntry(daily: true, entries: 1);
        AddCompletion(_clientA, entry, LocalToUtc(2026, 12, 1, 23, 59));
        SetLocalNow(2026, 12, 2, 0, 1);

        var result = _sut.Complete(TokenA, entry.EntryId, null);

        Assert.True(result.Sucesso);
        Assert.Equal(2, CompletionsOf(_clientA));
        Assert.Equal(2, _context.ClientEntries.Count(c => c.EntryId == entry.EntryId));
    }

    [Theory]
    [InlineData("Invalid/Zone")]
    [InlineData("")]
    [InlineData(null)]
    public void Complete_ShouldUseSaoPauloFallback_WhenCampaignTimeZoneIsInvalid(string timeZone)
    {
        SetCampaign(c => c.Timezone = timeZone);
        var entry = AddEntry(daily: true, entries: 1);
        AddCompletion(_clientA, entry, LocalToUtc(2026, 12, 1, 23, 59));

        // Next local day (same UTC day): accepted under São Paulo.
        SetLocalNow(2026, 12, 2, 0, 1);
        Assert.True(_sut.Complete(TokenA, entry.EntryId, null).Sucesso);

        // Same local day (UTC day differs from 00:01 local): refused under São Paulo.
        SetLocalNow(2026, 12, 2, 23, 59);
        AssertRefused(_sut.Complete(TokenA, entry.EntryId, null), EntryCompletionCodes.ALREADY_COMPLETED_TODAY);
    }

    [Fact]
    public void ResolveTimeZone_ShouldReturnSaoPaulo_WhenIdIsUnknown()
    {
        var fallback = CampaignTimeZone.ResolveTimeZone("Not/AZone");
        var saoPaulo = CampaignTimeZone.ResolveTimeZone(SaoPaulo);

        Assert.Equal(saoPaulo.Id, fallback.Id);
        Assert.Equal(TimeSpan.FromHours(-3), saoPaulo.GetUtcOffset(new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc)));
    }

    [Fact]
    public void Complete_ShouldUseCampaignTimeZone_WhenItIsValid()
    {
        // In Tokyo (UTC+9) 02:59 UTC and 03:01 UTC on Dec 2 are the same local day.
        SetCampaign(c => c.Timezone = "Asia/Tokyo");
        var entry = AddEntry(daily: true, entries: 1);
        AddCompletion(_clientA, entry, LocalToUtc(2026, 12, 1, 23, 59));
        SetLocalNow(2026, 12, 2, 0, 1);

        AssertRefused(_sut.Complete(TokenA, entry.EntryId, null), EntryCompletionCodes.ALREADY_COMPLETED_TODAY);
    }

    // =====================================================================
    // Feature 008 — T010: level 1 link actions (honor system)
    // =====================================================================

    private ClientEntry SingleCompletionOf(Client client) =>
        Assert.Single(_context.ClientEntries.Where(c => c.ClientId == client.ClientId));

    [Fact]
    public void Complete_ShouldCredit_WhenLinkTypeIsInstagramFollow()
    {
        var entry = AddEntry(type: EntryActionType.InstagramFollow, entries: 4, targetUrl: "https://instagram.com/viralt");

        var result = _sut.Complete(TokenA, entry.EntryId, "ignorado");

        Assert.True(result.Sucesso);
        Assert.Equal(4, result.EntriesEarned);
        Assert.Equal(4, result.TotalEntries);
        Assert.Null(SingleCompletionOf(_clientA).EntryValue);
    }

    [Theory]
    [InlineData(EntryActionType.YouTube)]
    [InlineData(EntryActionType.TikTok)]
    [InlineData(EntryActionType.Discord)]
    [InlineData(EntryActionType.Goodreads)]
    public void Complete_ShouldCredit_WhenEntryIsAnyLinkType(EntryActionType type)
    {
        var entry = AddEntry(type: type, entries: 2);

        Assert.True(_sut.Complete(TokenA, entry.EntryId, null).Sucesso);
        Assert.Equal(1, CompletionsOf(_clientA));
    }

    [Fact]
    public void Complete_ShouldReturnMandatoryPending_WhenMandatoryInstagramFollowIsPending()
    {
        var mandatory = AddEntry(type: EntryActionType.InstagramFollow, mandatory: true);
        var optional = AddEntry();

        AssertRefused(_sut.Complete(TokenA, optional.EntryId, null), EntryCompletionCodes.MANDATORY_PENDING);

        Assert.True(_sut.Complete(TokenA, mandatory.EntryId, null).Sucesso);
        Assert.True(_sut.Complete(TokenA, optional.EntryId, null).Sucesso);
    }

    [Fact]
    public void Complete_ShouldReturnLocked_WhenInstagramFollowNeedsMorePoints()
    {
        SetTotal(_clientA, 2);
        var entry = AddEntry(type: EntryActionType.InstagramFollow, unlockAfterPoints: 5);

        var result = _sut.Complete(TokenA, entry.EntryId, null);

        Assert.Equal(EntryCompletionCodes.LOCKED, result.Code);
        Assert.Equal(3, result.PointsMissing);
        Assert.Empty(_context.ClientEntries);
    }

    [Fact]
    public void Complete_ShouldTreatLegacyDailyInstagramFollowAsOnceOnly()
    {
        // Feature 011 (FR-007): follow (2) is once only, even for a legacy row still marked daily.
        var entry = AddEntry(type: EntryActionType.InstagramFollow, daily: true, entries: 1);

        Assert.True(_sut.Complete(TokenA, entry.EntryId, null).Sucesso);
        AssertRefused(_sut.Complete(TokenA, entry.EntryId, null), EntryCompletionCodes.ALREADY_COMPLETED);

        SetLocalNow(2026, 12, 2, 9, 0);
        AssertRefused(_sut.Complete(TokenA, entry.EntryId, null), EntryCompletionCodes.ALREADY_COMPLETED);
        Assert.Equal(1, CompletionsOf(_clientA));
    }

    [Fact]
    public void Complete_ShouldReturnAlreadyCompleted_WhenNonDailyInstagramFollowWasCompleted()
    {
        var entry = AddEntry(type: EntryActionType.InstagramFollow);
        Assert.True(_sut.Complete(TokenA, entry.EntryId, null).Sucesso);

        AssertRefused(_sut.Complete(TokenA, entry.EntryId, null), EntryCompletionCodes.ALREADY_COMPLETED);
    }

    [Theory]
    // Feature 009: level 3 is enabled; only level 4 stays unavailable.
    [InlineData(EntryActionType.ShopifyPurchase)]
    [InlineData(EntryActionType.WooCommercePurchase)]
    public void Complete_ShouldReturnEntryTypeUnavailable_WhenTypeIsLevel4(EntryActionType type)
    {
        var entry = AddEntry(type: type);

        AssertRefused(_sut.Complete(TokenA, entry.EntryId, null), EntryCompletionCodes.ENTRY_TYPE_UNAVAILABLE);
        Assert.Empty(_context.ClientEntries);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Complete_ShouldReturnEntryTypeUnavailable_WhenLinkEntryHasNoTargetUrl(string url)
    {
        var entry = AddEntry(type: EntryActionType.InstagramFollow, targetUrl: url);

        AssertRefused(_sut.Complete(TokenA, entry.EntryId, null), EntryCompletionCodes.ENTRY_TYPE_UNAVAILABLE);
        Assert.Empty(_context.ClientEntries);
    }

    [Fact]
    public void Complete_ShouldNotBlock_WhenPendingMandatoryLinkHasNoTargetUrl()
    {
        AddEntry(type: EntryActionType.VisitPage, mandatory: true, targetUrl: null);
        var optional = AddEntry(type: EntryActionType.InstagramFollow);

        Assert.True(_sut.Complete(TokenA, optional.EntryId, null).Sucesso);
    }

    [Fact]
    public void IsCompletable_ShouldRequireEnabledTypeAndLinkUrl()
    {
        Assert.True(EntryCompletionService.IsCompletable(new CampaignEntry { EntryType = (int)EntryActionType.Twitch, TargetUrl = "https://twitch.tv/x" }));
        Assert.False(EntryCompletionService.IsCompletable(new CampaignEntry { EntryType = (int)EntryActionType.Twitch, TargetUrl = null }));
        // Non-link enabled types do not need a link.
        Assert.True(EntryCompletionService.IsCompletable(new CampaignEntry { EntryType = (int)EntryActionType.SecretCode }));
        Assert.True(EntryCompletionService.IsCompletable(new CampaignEntry { EntryType = (int)EntryActionType.AddToCalendar }));
        Assert.False(EntryCompletionService.IsCompletable(new CampaignEntry { EntryType = (int)EntryActionType.ShopifyPurchase, TargetUrl = "https://x.com" }));
        Assert.False(EntryCompletionService.IsCompletable(null));
    }

    // =====================================================================
    // Feature 008 — T022: level 2 answer actions
    // =====================================================================

    private const string SecretCode = "VIRALT2026";
    private const string ValidWallet = "0x52908400098527886E0F7030069857D2E4169EE7";

    private CampaignEntry AddSecretCode(bool daily = false) =>
        AddEntry(type: EntryActionType.SecretCode, targetUrl: null, entryValue: SecretCode, daily: daily, entries: 5);

    private void FailSecretCode(CampaignEntry entry, int times, string token = TokenA)
    {
        for (var i = 0; i < times; i++)
            AssertRefused(_sut.Complete(token, entry.EntryId, "ERRADO"), EntryCompletionCodes.WRONG_CODE);
    }

    // ---------- 8 secret code ----------

    [Fact]
    public void Complete_ShouldCreditAndStoreCode_WhenSecretCodeIsRight()
    {
        var entry = AddSecretCode();

        var result = _sut.Complete(TokenA, entry.EntryId, SecretCode);

        Assert.True(result.Sucesso);
        Assert.Equal(5, result.TotalEntries);
        Assert.Equal(SecretCode, SingleCompletionOf(_clientA).EntryValue);
    }

    [Theory]
    [InlineData("viralt2026")]
    [InlineData("  Viralt2026  ")]
    [InlineData("viralt2026 ")]
    public void Complete_ShouldCredit_WhenSecretCodeDiffersOnlyInCaseOrSurroundingSpaces(string answer)
    {
        var entry = AddSecretCode();

        var result = _sut.Complete(TokenA, entry.EntryId, answer);

        Assert.True(result.Sucesso);
        Assert.Equal(answer.Trim(), SingleCompletionOf(_clientA).EntryValue);
    }

    [Theory]
    [InlineData("VIRALT2025")]
    [InlineData("VIRALT 2026")]
    [InlineData("")]
    [InlineData(null)]
    public void Complete_ShouldReturnWrongCode_WhenSecretCodeDoesNotMatch(string answer)
    {
        var entry = AddSecretCode();

        var result = _sut.Complete(TokenA, entry.EntryId, answer);

        AssertRefused(result, EntryCompletionCodes.WRONG_CODE);
        Assert.Null(result.RetryAfterSeconds);
        Assert.Empty(_context.ClientEntries);
        _context.Entry(_clientA).Reload();
        Assert.Equal(0, _clientA.TotalEntries);
    }

    [Fact]
    public void Complete_ShouldBlockWithRetryAfter_WhenFifthWrongCodeInARow()
    {
        var entry = AddSecretCode();
        FailSecretCode(entry, EntryCompletionService.SECRET_CODE_MAX_FAILURES - 1);

        var fifth = _sut.Complete(TokenA, entry.EntryId, "ERRADO");

        AssertRefused(fifth, EntryCompletionCodes.TOO_MANY_ATTEMPTS);
        Assert.Equal(600, fifth.RetryAfterSeconds);
    }

    [Fact]
    public void Complete_ShouldRefuseRightCode_WhileBlocked()
    {
        var entry = AddSecretCode();
        FailSecretCode(entry, 4);
        _sut.Complete(TokenA, entry.EntryId, "ERRADO");

        _clock.Advance(TimeSpan.FromMinutes(9));
        var blocked = _sut.Complete(TokenA, entry.EntryId, SecretCode);

        AssertRefused(blocked, EntryCompletionCodes.TOO_MANY_ATTEMPTS);
        Assert.Equal(60, blocked.RetryAfterSeconds);
        Assert.Empty(_context.ClientEntries);
    }

    [Fact]
    public void Complete_ShouldAcceptRightCode_WhenBlockExpiresAfter10Minutes()
    {
        var entry = AddSecretCode();
        FailSecretCode(entry, 4);
        _sut.Complete(TokenA, entry.EntryId, "ERRADO");

        _clock.Advance(EntryCompletionService.SECRET_CODE_BLOCK_DURATION);
        var result = _sut.Complete(TokenA, entry.EntryId, SecretCode);

        Assert.True(result.Sucesso);
        Assert.Equal(SecretCode, SingleCompletionOf(_clientA).EntryValue);
    }

    [Fact]
    public void Complete_ShouldStartNewStreak_WhenBlockExpires()
    {
        var entry = AddSecretCode();
        FailSecretCode(entry, 4);
        _sut.Complete(TokenA, entry.EntryId, "ERRADO");
        _clock.Advance(TimeSpan.FromMinutes(10).Add(TimeSpan.FromSeconds(1)));

        // Four new wrong codes are plain WRONG_CODE again; the fifth blocks again.
        FailSecretCode(entry, 4);
        var fifth = _sut.Complete(TokenA, entry.EntryId, "ERRADO");

        Assert.Equal(EntryCompletionCodes.TOO_MANY_ATTEMPTS, fifth.Code);
        Assert.Equal(600, fifth.RetryAfterSeconds);
    }

    [Fact]
    public void Complete_ShouldResetCounter_WhenRightCodeIsSent()
    {
        var entry = AddSecretCode(daily: true);
        FailSecretCode(entry, 4);
        Assert.True(_sut.Complete(TokenA, entry.EntryId, SecretCode).Sucesso);

        // Next local day: the streak started from zero, so 4 more errors do not block.
        SetLocalNow(2026, 12, 2, 9, 0);
        FailSecretCode(entry, 4);
        Assert.True(_sut.Complete(TokenA, entry.EntryId, SecretCode).Sucesso);
        Assert.Equal(2, CompletionsOf(_clientA));
    }

    [Fact]
    public void Complete_ShouldCountFailuresPerParticipant_WhenAnotherParticipantIsBlocked()
    {
        var entry = AddSecretCode();
        FailSecretCode(entry, 4);
        Assert.Equal(EntryCompletionCodes.TOO_MANY_ATTEMPTS, _sut.Complete(TokenA, entry.EntryId, "ERRADO").Code);

        Assert.True(_sut.Complete(TokenB, entry.EntryId, SecretCode).Sucesso);
    }

    [Theory]
    [InlineData("VIRALT2026", "VIRALT2026", true)]
    [InlineData(" viralt2026 ", "VIRALT2026", true)]
    [InlineData("VIRALT2026", "viralt2026", true)]
    [InlineData("VIRALT202", "VIRALT2026", false)]
    [InlineData("", "VIRALT2026", false)]
    [InlineData(null, "VIRALT2026", false)]
    [InlineData("", "", false)]
    [InlineData("x", null, false)]
    public void SecretCodeMatches_ShouldCompareTrimmedIgnoringCase(string answer, string code, bool expected)
    {
        Assert.Equal(expected, EntryCompletionService.SecretCodeMatches(answer, code));
    }

    [Fact]
    public void AttemptsKey_ShouldBeScopedToParticipantAndEntry()
    {
        Assert.NotEqual(EntryCompletionService.AttemptsKey(1, 2), EntryCompletionService.AttemptsKey(2, 1));
        Assert.Equal(EntryCompletionService.AttemptsKey(7, 45), EntryCompletionService.AttemptsKey(7, 45));
    }

    // ---------- 7 bonus question ----------

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("    ")]
    public void Complete_ShouldReturnInvalidAnswer_WhenBonusAnswerIsBlank(string answer)
    {
        var entry = AddEntry(type: EntryActionType.BonusFormField, targetUrl: null);

        AssertRefused(_sut.Complete(TokenA, entry.EntryId, answer), EntryCompletionCodes.INVALID_ANSWER);
        Assert.Empty(_context.ClientEntries);
    }

    [Fact]
    public void Complete_ShouldReturnInvalidAnswer_WhenBonusAnswerHas301Characters()
    {
        var entry = AddEntry(type: EntryActionType.BonusFormField, targetUrl: null);

        AssertRefused(_sut.Complete(TokenA, entry.EntryId, new string('a', 301)), EntryCompletionCodes.INVALID_ANSWER);
    }

    [Fact]
    public void Complete_ShouldStoreTrimmedAnswer_WhenBonusAnswerHas300Characters()
    {
        var entry = AddEntry(type: EntryActionType.BonusFormField, targetUrl: null);
        var answer = new string('a', 300);

        Assert.True(_sut.Complete(TokenA, entry.EntryId, "  " + answer + "  ").Sucesso);
        Assert.Equal(answer, SingleCompletionOf(_clientA).EntryValue);
    }

    // ---------- 22 crypto wallet ----------

    [Theory]
    [InlineData("0x1234567890123456789012")]                     // 24 characters
    [InlineData("0x52908400098527886E0F7030069857D2E4169EE!")]   // invalid character
    [InlineData("0x5290840009852788 6E0F7030069857D2E4169EE7")]  // inner space
    [InlineData("<script>alert(1)</script>aaaaaaaaaaaaa")]
    [InlineData("")]
    [InlineData(null)]
    public void Complete_ShouldReturnInvalidWallet_WhenAddressIsInvalid(string address)
    {
        var entry = AddEntry(type: EntryActionType.CryptoWallet, targetUrl: null);

        AssertRefused(_sut.Complete(TokenA, entry.EntryId, address), EntryCompletionCodes.INVALID_WALLET);
        Assert.Empty(_context.ClientEntries);
    }

    [Fact]
    public void Complete_ShouldReturnInvalidWallet_WhenAddressHas129Characters()
    {
        var entry = AddEntry(type: EntryActionType.CryptoWallet, targetUrl: null);

        AssertRefused(_sut.Complete(TokenA, entry.EntryId, new string('a', 129)), EntryCompletionCodes.INVALID_WALLET);
    }

    [Fact]
    public void Complete_ShouldStoreTrimmedWallet_WhenAddressIsValid()
    {
        var entry = AddEntry(type: EntryActionType.CryptoWallet, targetUrl: null);

        Assert.True(_sut.Complete(TokenA, entry.EntryId, " " + ValidWallet + " ").Sucesso);
        Assert.Equal(ValidWallet, SingleCompletionOf(_clientA).EntryValue);
    }

    [Theory]
    [InlineData("0x52908400098527886E0F7030069857D2E4169EE7", true)]
    [InlineData("bc1qar0srrr7xfkvy5l643lydnw9re59gtzzwf5mdq", true)]
    [InlineData("cosmos:abc_def-0123456789012345", true)]
    [InlineData("abcdefghijklmnopqrstuvwxy", false)] // 25
    [InlineData("abcdefghijklmnopqrstuvwxyz", true)] // 26
    [InlineData("0x5290840009852788.6E0F7030069857D2E4169EE7", false)]
    [InlineData(null, false)]
    public void IsValidWallet_ShouldAccept26To128AllowedCharacters(string address, bool expected)
    {
        Assert.Equal(expected, EntryCompletionService.IsValidWallet(address));
    }

    // ---------- entry_value stored only for 7, 8 and 22 ----------

    [Theory]
    [InlineData(EntryActionType.VisitPage)]
    [InlineData(EntryActionType.InstagramFollow)]
    [InlineData(EntryActionType.CreateYourOwn)]
    [InlineData(EntryActionType.AddToCalendar)]
    public void Complete_ShouldNotStoreEntryValue_WhenTypeIsNotAnAnswerType(EntryActionType type)
    {
        var entry = AddEntry(type: type);

        Assert.True(_sut.Complete(TokenA, entry.EntryId, "valor qualquer").Sucesso);
        Assert.Null(SingleCompletionOf(_clientA).EntryValue);
    }

    [Theory]
    [InlineData(EntryActionType.BonusFormField, " Morango ", "Morango")]
    [InlineData(EntryActionType.SecretCode, " viralt2026 ", "viralt2026")]
    [InlineData(EntryActionType.CryptoWallet, ValidWallet, ValidWallet)]
    public void Complete_ShouldStoreTrimmedEntryValue_WhenTypeIsAnAnswerType(EntryActionType type, string sent, string stored)
    {
        var entry = AddEntry(type: type, targetUrl: null, entryValue: type == EntryActionType.SecretCode ? SecretCode : null);

        Assert.True(_sut.Complete(TokenA, entry.EntryId, sent).Sucesso);
        Assert.Equal(stored, SingleCompletionOf(_clientA).EntryValue);
    }
}

internal static class DateTimeTestExtensions
{
    public static DateTime ToUnspecified(this DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Unspecified);
}
