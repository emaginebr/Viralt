using Moq;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.Repository;
using Viralt.Infra.Repository;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T009 (feature 015, research R2/R3, data-model.md) — <see cref="CampaignPerformanceService"/>: daily
/// series of valid registrations in the campaign time zone (zero days filled, period rules, 366-day cut,
/// invalid time zone → <c>America/Sao_Paulo</c>) and return per entry (zeros for entries without
/// completions, ordering completions → points → sortOrder → entryId); other owner / missing → null.
/// </summary>
public class CampaignPerformanceServiceTests
{
    private const long Owner = 1;
    private const long OtherOwner = 2;
    private const long CampaignId = 100;
    private const string SaoPaulo = "America/Sao_Paulo";

    private readonly Mock<ICampaignRepository<Campaign>> _campaignRepo = new();
    private readonly Mock<IClientRepository<Client>> _clientRepo = new();
    private readonly Mock<ICampaignEntryRepository<CampaignEntry>> _entryRepo = new();
    private FixedTimeProvider _clock = new(new DateTimeOffset(2027, 1, 14, 15, 0, 0, TimeSpan.Zero));

    public CampaignPerformanceServiceTests()
    {
        _clientRepo.Setup(r => r.ListCreatedAtByCampaign(It.IsAny<long>())).Returns(new List<DateTime>());
        _entryRepo.Setup(r => r.ListEntries(It.IsAny<long>())).Returns(new List<CampaignEntry>());
        _entryRepo.Setup(r => r.SummarizeApprovedCompletions(It.IsAny<long>()))
            .Returns(new List<(long, int, long, int)>());
    }

    // ---------- helpers ----------

    private CampaignPerformanceService Sut() =>
        new(_campaignRepo.Object, _clientRepo.Object, _entryRepo.Object, _clock);

    private void GivenNow(int year, int month, int day, int hour = 15, int minute = 0) =>
        _clock = new FixedTimeProvider(new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.Zero));

    private Campaign GivenCampaign(DateTime? start = null, DateTime? end = null, string timezone = SaoPaulo, long owner = Owner)
    {
        var campaign = new Campaign
        {
            CampaignId = CampaignId, UserId = owner, Title = "Campanha", Slug = "campanha",
            Timezone = timezone, StartTime = start, EndTime = end
        };
        _campaignRepo.Setup(r => r.GetById(CampaignId)).Returns(campaign);
        return campaign;
    }

    private void GivenRegistrations(params DateTime[] createdAtUtc) =>
        _clientRepo.Setup(r => r.ListCreatedAtByCampaign(CampaignId)).Returns(createdAtUtc.ToList());

    private void GivenEntries(params CampaignEntry[] entries) =>
        _entryRepo.Setup(r => r.ListEntries(CampaignId)).Returns(entries.ToList());

    private void GivenCompletions(params (long EntryId, int Completions, long Points, int Participants)[] summary) =>
        _entryRepo.Setup(r => r.SummarizeApprovedCompletions(CampaignId)).Returns(summary.ToList());

    private static CampaignEntry Entry(long id, int sortOrder, string title = null) => new()
    {
        EntryId = id, CampaignId = CampaignId, SortOrder = sortOrder, Title = title ?? $"Tarefa {id}",
        EntryType = (int)EntryActionType.VisitPage
    };

    private static Dictionary<string, int> Series(CampaignPerformanceInfo info) =>
        info.Daily.ToDictionary(d => d.Date, d => d.Registrations);

    // ---------- series ----------

    [Fact]
    public void Get_ShouldFillTheDaysWithoutRegistrationsWithZero()
    {
        // start 2027-01-11 00:00 local (03:00 UTC); today 2027-01-14 12:00 local
        GivenCampaign(start: new DateTime(2027, 1, 11, 3, 0, 0));
        GivenRegistrations(
            new DateTime(2027, 1, 11, 12, 0, 0),
            new DateTime(2027, 1, 11, 13, 0, 0),
            new DateTime(2027, 1, 13, 12, 0, 0));

        var result = Sut().Get(CampaignId, Owner);

        Assert.NotNull(result);
        Assert.Equal(CampaignId, result.CampaignId);
        Assert.Equal(SaoPaulo, result.Timezone);
        Assert.Equal("2027-01-11", result.From);
        Assert.Equal("2027-01-14", result.To);
        Assert.Equal(new[] { "2027-01-11", "2027-01-12", "2027-01-13", "2027-01-14" }, result.Daily.Select(d => d.Date));
        Assert.Equal(new[] { 2, 0, 1, 0 }, result.Daily.Select(d => d.Registrations));
        Assert.Equal(3, result.TotalParticipants);
        Assert.True(result.Sucesso);
    }

    [Fact]
    public void Get_ShouldCountALateEveningRegistrationOnTheLocalDay()
    {
        // 23:30 in São Paulo on 2027-01-11 = 02:30 UTC on 2027-01-12
        GivenCampaign(start: new DateTime(2027, 1, 11, 3, 0, 0));
        GivenRegistrations(new DateTime(2027, 1, 12, 2, 30, 0));

        var series = Series(Sut().Get(CampaignId, Owner));

        Assert.Equal(1, series["2027-01-11"]);
        Assert.Equal(0, series["2027-01-12"]);
    }

    [Fact]
    public void Get_ShouldCountOnlyTheRegistrationsReturnedByTheRepository_WhichExcludesDisqualified()
    {
        // The service reads only ListCreatedAtByCampaign (valid participants); the filter itself is covered
        // in CampaignPerformanceRepositoryTests and end to end below.
        GivenCampaign(start: new DateTime(2027, 1, 11, 3, 0, 0));
        GivenRegistrations(new DateTime(2027, 1, 12, 12, 0, 0));

        var result = Sut().Get(CampaignId, Owner);

        Assert.Equal(1, result.TotalParticipants);
        Assert.Equal(1, result.Daily.Sum(d => d.Registrations));
        _clientRepo.Verify(r => r.ListCreatedAtByCampaign(CampaignId), Times.Once);
    }

    [Fact]
    public void Get_ShouldIgnoreDisqualifiedParticipants_EndToEndWithTheRealRepositories()
    {
        using var db = new ReferralFixture();
        var campaign = db.CampaignX;
        campaign.Timezone = SaoPaulo;
        campaign.StartTime = new DateTime(2026, 11, 1, 3, 0, 0);
        campaign.EndTime = new DateTime(2026, 11, 3, 2, 59, 0); // last local day 2026-11-02
        db.Context.Clients.Add(new Client
        {
            CampaignId = campaign.CampaignId, Token = "t-disq", ReferralToken = "DISQ", Name = "D",
            Email = "d@example.com", CreatedAt = new DateTime(2026, 11, 2, 12, 0, 0), IsDisqualified = true
        });
        db.Context.SaveChanges();
        var sut = new CampaignPerformanceService(new CampaignRepository(db.Context), new ClientRepository(db.Context),
            new CampaignEntryRepository(db.Context), _clock);

        var result = sut.Get(campaign.CampaignId, campaign.UserId);

        // Ana (2026-11-01 00:00 UTC = 2026-10-31 21:00 local) is valid; the disqualified one is not counted.
        Assert.Equal(1, result.TotalParticipants);
        Assert.Equal("2026-10-31", result.From);
        Assert.Equal("2026-11-02", result.To);
        Assert.Equal(new[] { 1, 0, 0 }, result.Daily.Select(d => d.Registrations));
        var entry = Assert.Single(result.Entries);
        Assert.Equal(db.EntryOfX.EntryId, entry.EntryId);
        Assert.Equal(1, entry.Completions);
        Assert.Equal(2, entry.Points);
        Assert.Equal(1, entry.Participants);
    }

    [Fact]
    public void Get_ShouldEndTheSeriesOnTheLastDayOfAnEndedCampaign()
    {
        GivenNow(2027, 1, 20);
        // end 2027-01-04 23:59 local = 2027-01-05 02:59 UTC
        GivenCampaign(start: new DateTime(2027, 1, 2, 3, 0, 0), end: new DateTime(2027, 1, 5, 2, 59, 0));
        GivenRegistrations(new DateTime(2027, 1, 2, 12, 0, 0), new DateTime(2027, 1, 3, 12, 0, 0));

        var result = Sut().Get(CampaignId, Owner);

        Assert.Equal("2027-01-02", result.From);
        Assert.Equal("2027-01-04", result.To);
        Assert.Equal(new[] { 1, 1, 0 }, result.Daily.Select(d => d.Registrations));
    }

    [Fact]
    public void Get_ShouldNeverEndBeforeTheLastRegistration_WhenSomeoneRegisteredAfterTheEnd()
    {
        GivenNow(2027, 1, 20);
        GivenCampaign(start: new DateTime(2027, 1, 2, 3, 0, 0), end: new DateTime(2027, 1, 3, 2, 59, 0));
        GivenRegistrations(new DateTime(2027, 1, 2, 12, 0, 0), new DateTime(2027, 1, 4, 12, 0, 0));

        var result = Sut().Get(CampaignId, Owner);

        Assert.Equal("2027-01-04", result.To);
        Assert.Equal(new[] { 1, 0, 1 }, result.Daily.Select(d => d.Registrations));
    }

    [Fact]
    public void Get_ShouldReturnAnEmptySeries_ForAFutureCampaignWithoutRegistrations()
    {
        GivenCampaign(start: new DateTime(2027, 2, 1, 3, 0, 0), end: new DateTime(2027, 3, 1, 2, 59, 0));
        GivenEntries(Entry(40, 0));

        var result = Sut().Get(CampaignId, Owner);

        Assert.Null(result.From);
        Assert.Null(result.To);
        Assert.Empty(result.Daily);
        Assert.Equal(0, result.TotalParticipants);
        var entry = Assert.Single(result.Entries);
        Assert.Equal(0, entry.Completions);
    }

    [Fact]
    public void Get_ShouldStartOnTheFirstRegistration_WhenTheCampaignHasNoStart()
    {
        GivenCampaign(start: null);
        GivenRegistrations(new DateTime(2027, 1, 13, 12, 0, 0), new DateTime(2027, 1, 12, 12, 0, 0));

        var result = Sut().Get(CampaignId, Owner);

        Assert.Equal("2027-01-12", result.From);
        Assert.Equal("2027-01-14", result.To);
        Assert.Equal(new[] { 1, 1, 0 }, result.Daily.Select(d => d.Registrations));
    }

    [Fact]
    public void Get_ShouldStartOnTheFirstRegistration_WhenItIsBeforeTheStart()
    {
        GivenCampaign(start: new DateTime(2027, 1, 13, 3, 0, 0));
        GivenRegistrations(new DateTime(2027, 1, 12, 12, 0, 0));

        Assert.Equal("2027-01-12", Sut().Get(CampaignId, Owner).From);
    }

    [Fact]
    public void Get_ShouldKeepOnlyTheLast366Days_ButCountEveryParticipantInTheTotal()
    {
        GivenNow(2027, 6, 30);
        GivenCampaign(start: null);
        GivenRegistrations(
            new DateTime(2025, 1, 10, 12, 0, 0),
            new DateTime(2026, 6, 29, 12, 0, 0),  // one day before the cut
            new DateTime(2026, 6, 30, 12, 0, 0),  // first day kept
            new DateTime(2027, 6, 30, 12, 0, 0));

        var result = Sut().Get(CampaignId, Owner);

        Assert.Equal(CampaignPerformanceService.MAX_DAYS, result.Daily.Count);
        Assert.Equal("2026-06-30", result.From);
        Assert.Equal("2027-06-30", result.To);
        Assert.Equal(result.From, result.Daily.First().Date);
        Assert.Equal(result.To, result.Daily.Last().Date);
        Assert.Equal(1, result.Daily.First().Registrations);
        Assert.Equal(2, result.Daily.Sum(d => d.Registrations));
        Assert.Equal(4, result.TotalParticipants);
    }

    [Theory]
    [InlineData("Mars/Olympus_Mons")]
    [InlineData("")]
    [InlineData(null)]
    public void Get_ShouldUseSaoPaulo_WhenTheCampaignTimeZoneIsInvalidOrBlank(string timezone)
    {
        GivenCampaign(start: new DateTime(2027, 1, 11, 3, 0, 0), timezone: timezone);
        GivenRegistrations(new DateTime(2027, 1, 12, 2, 30, 0)); // 23:30 of 2027-01-11 in São Paulo

        var result = Sut().Get(CampaignId, Owner);

        Assert.Equal(SaoPaulo, result.Timezone);
        Assert.Equal(1, Series(result)["2027-01-11"]);
    }

    [Fact]
    public void Get_ShouldUseTheCampaignTimeZone_WhenItIsValid()
    {
        GivenCampaign(start: new DateTime(2027, 1, 11, 0, 0, 0), timezone: "Europe/Lisbon");
        GivenRegistrations(new DateTime(2027, 1, 12, 2, 30, 0)); // same day in Lisbon (UTC+0 in January)

        var result = Sut().Get(CampaignId, Owner);

        Assert.Equal("Europe/Lisbon", result.Timezone);
        Assert.Equal(0, Series(result)["2027-01-11"]);
        Assert.Equal(1, Series(result)["2027-01-12"]);
    }

    // ---------- entries ----------

    [Fact]
    public void Get_ShouldListEntriesWithoutCompletionsWithZeros()
    {
        GivenCampaign();
        GivenEntries(Entry(40, 0, "Siga"), Entry(41, 1, "Visite"));
        GivenCompletions((40, 6, 18, 5));

        var entries = Sut().Get(CampaignId, Owner).Entries;

        Assert.Equal(2, entries.Count);
        Assert.Equal(40, entries[0].EntryId);
        Assert.Equal("Siga", entries[0].Title);
        Assert.Equal((int)EntryActionType.VisitPage, entries[0].EntryType);
        Assert.Equal(6, entries[0].Completions);
        Assert.Equal(18, entries[0].Points);
        Assert.Equal(5, entries[0].Participants);
        Assert.Equal(41, entries[1].EntryId);
        Assert.Equal(0, entries[1].Completions);
        Assert.Equal(0, entries[1].Points);
        Assert.Equal(0, entries[1].Participants);
    }

    [Fact]
    public void Get_ShouldIgnoreCompletionsOfEntriesThatAreNoLongerInTheCampaign()
    {
        GivenCampaign();
        GivenEntries(Entry(40, 0));
        GivenCompletions((40, 1, 1, 1), (999, 50, 50, 50));

        var entry = Assert.Single(Sut().Get(CampaignId, Owner).Entries);
        Assert.Equal(40, entry.EntryId);
    }

    [Fact]
    public void Get_ShouldOrderEntriesByCompletionsThenPointsThenSortOrderThenId()
    {
        GivenCampaign();
        GivenEntries(
            Entry(10, sortOrder: 2),
            Entry(11, sortOrder: 0),
            Entry(9, sortOrder: 0),
            Entry(20, sortOrder: 5),
            Entry(30, sortOrder: 9),
            Entry(1, sortOrder: 0));
        GivenCompletions(
            (10, 5, 10, 5),
            (11, 5, 10, 5),
            (9, 5, 10, 4),
            (20, 5, 20, 5),
            (30, 7, 1, 7));

        var order = Sut().Get(CampaignId, Owner).Entries.Select(e => e.EntryId);

        Assert.Equal(new long[] { 30, 20, 9, 11, 10, 1 }, order);
    }

    // ---------- access ----------

    [Fact]
    public void Get_ShouldReturnNull_ForAnotherOwner()
    {
        GivenCampaign(owner: OtherOwner);
        GivenRegistrations(new DateTime(2027, 1, 12, 12, 0, 0));

        Assert.Null(Sut().Get(CampaignId, Owner));
        _clientRepo.Verify(r => r.ListCreatedAtByCampaign(It.IsAny<long>()), Times.Never);
        _entryRepo.Verify(r => r.SummarizeApprovedCompletions(It.IsAny<long>()), Times.Never);
    }

    [Fact]
    public void Get_ShouldReturnNull_WhenTheCampaignDoesNotExist()
    {
        Assert.Null(Sut().Get(12345, Owner));
        _clientRepo.Verify(r => r.ListCreatedAtByCampaign(It.IsAny<long>()), Times.Never);
    }
}
