using Microsoft.EntityFrameworkCore;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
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
        EntryActionType type = EntryActionType.VisitPage)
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
            TargetUrl = "https://exemplo.com"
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
        var entry = AddEntry(type: EntryActionType.InstagramFollow);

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
        AddEntry(mandatory: true, type: EntryActionType.InstagramFollow);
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
        Assert.Equal("valor", completion.EntryValue);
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
        var fallback = EntryCompletionService.ResolveTimeZone("Not/AZone");
        var saoPaulo = EntryCompletionService.ResolveTimeZone(SaoPaulo);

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
}

internal static class DateTimeTestExtensions
{
    public static DateTime ToUnspecified(this DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Unspecified);
}
