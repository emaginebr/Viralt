using Moq;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.DTO.Dashboard;
using Viralt.Infra.Interfaces.Repository;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T009 (feature 018, research R5, data-model.md, contracts/api-dashboard.md) — <see cref="DashboardOverviewService"/>:
/// period 7/30/90 (anything else → <c>INVALID_PERIOD</c>), daily series with zero days filled, day boundaries in the
/// time zone (period start = local midnight of <c>from</c> converted to UTC), readable owners
/// (<see cref="IAccessService.ReadableOwnerIds"/>), totals, ordering of entry types and of the top 5 campaigns, and the
/// account without campaigns. The exclusion of disqualified / pending / rejected lives in the repository queries
/// (covered by <c>DashboardRepositoryTests</c>); here only what the service controls.
/// </summary>
public class DashboardOverviewServiceTests
{
    private const long Owner = 1;
    private const long Member = 2;
    private const long Stranger = 3;
    private const string SaoPaulo = "America/Sao_Paulo";

    private readonly Mock<ICampaignRepository<Campaign>> _campaignRepo = new();
    private readonly Mock<IClientRepository<Client>> _clientRepo = new();
    private readonly Mock<ICampaignEntryRepository<CampaignEntry>> _entryRepo = new();
    private readonly Mock<IReferralRepository<Referral>> _referralRepo = new();
    private readonly Mock<IAccessService> _access = new();

    // 2027-01-14 15:00 UTC = 12:00 in São Paulo (UTC−3, no DST)
    private FixedTimeProvider _clock = new(new DateTimeOffset(2027, 1, 14, 15, 0, 0, TimeSpan.Zero));

    private List<(long CampaignId, string Title, string Slug, int Status, long ViewCount)> _campaigns = new();

    public DashboardOverviewServiceTests()
    {
        _access.Setup(a => a.ReadableOwnerIds(It.IsAny<long>())).Returns((long id) => new List<long> { id });
        // campaigns of the owner are returned only when the owner is among the readable owners
        _campaignRepo.Setup(r => r.ListSummariesByOwners(It.IsAny<IReadOnlyCollection<long>>()))
            .Returns((IReadOnlyCollection<long> owners) => owners.Contains(Owner)
                ? _campaigns
                : new List<(long, string, string, int, long)>());
        _clientRepo.Setup(r => r.SummarizeByCampaigns(It.IsAny<IReadOnlyCollection<long>>()))
            .Returns(new List<(long, int, long)>());
        _clientRepo.Setup(r => r.ListCreatedAtByCampaigns(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<DateTime>()))
            .Returns(new List<(long, DateTime)>());
        _entryRepo.Setup(r => r.SummarizeApprovedCompletionsByType(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<DateTime>()))
            .Returns(new List<(int, int, long, int, int)>());
        _referralRepo.Setup(r => r.CountByCampaigns(It.IsAny<IReadOnlyCollection<long>>())).Returns(0);
    }

    // ---------- helpers ----------

    private DashboardOverviewService Sut() =>
        new(_campaignRepo.Object, _clientRepo.Object, _entryRepo.Object, _referralRepo.Object, _access.Object, _clock);

    private void GivenNow(int year, int month, int day, int hour, int minute = 0) =>
        _clock = new FixedTimeProvider(new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.Zero));

    private void GivenCampaigns(params (long CampaignId, string Title, string Slug, int Status, long ViewCount)[] campaigns) =>
        _campaigns = campaigns.ToList();

    private static (long, string, string, int, long) Campaign(long id, int status = 2, long views = 0) =>
        (id, $"Campanha {id}", $"campanha-{id}", status, views);

    private void GivenTotals(params (long CampaignId, int Participants, long Points)[] totals) =>
        _clientRepo.Setup(r => r.SummarizeByCampaigns(It.IsAny<IReadOnlyCollection<long>>())).Returns(totals.ToList());

    private void GivenRegistrations(params (long CampaignId, DateTime CreatedAtUtc)[] registrations) =>
        _clientRepo.Setup(r => r.ListCreatedAtByCampaigns(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<DateTime>()))
            .Returns(registrations.ToList());

    private void GivenEntryTypes(params (int EntryType, int Completions, long Points, int Participants, int Campaigns)[] rows) =>
        _entryRepo.Setup(r => r.SummarizeApprovedCompletionsByType(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<DateTime>()))
            .Returns(rows.ToList());

    private static Dictionary<string, int> Series(DashboardOverviewInfo info) =>
        info.Daily.ToDictionary(d => d.Date, d => d.Registrations);

    // ---------- period ----------

    [Theory]
    [InlineData(7, "2027-01-08")]
    [InlineData(30, "2026-12-16")]
    [InlineData(90, "2026-10-17")]
    public void GetOverview_ShouldCoverTheLastDaysUpToToday_ForEachValidPeriod(int days, string expectedFrom)
    {
        GivenCampaigns(Campaign(10));

        var result = Sut().GetOverview(Owner, days, SaoPaulo);

        Assert.Equal(days, result.Days);
        Assert.Equal(SaoPaulo, result.Timezone);
        Assert.Equal(expectedFrom, result.From);
        Assert.Equal("2027-01-14", result.To);
        Assert.Equal(days, result.Daily.Count);
        Assert.Equal(expectedFrom, result.Daily.First().Date);
        Assert.Equal("2027-01-14", result.Daily.Last().Date);
        Assert.True(result.Sucesso);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(14)]
    [InlineData(31)]
    [InlineData(365)]
    [InlineData(-7)]
    public void GetOverview_ShouldThrowInvalidPeriod_WhenTheDaysAreNot7_30Or90(int days)
    {
        GivenCampaigns(Campaign(10));

        var ex = Assert.Throws<DomainValidationException>(() => Sut().GetOverview(Owner, days, SaoPaulo));

        Assert.Equal(DashboardOverviewService.INVALID_PERIOD, ex.Code);
        _campaignRepo.Verify(r => r.ListSummariesByOwners(It.IsAny<IReadOnlyCollection<long>>()), Times.Never);
        _access.Verify(a => a.ReadableOwnerIds(It.IsAny<long>()), Times.Never);
    }

    // ---------- daily series ----------

    [Fact]
    public void GetOverview_ShouldFillTheDaysWithoutRegistrationsWithZero()
    {
        GivenCampaigns(Campaign(10));
        GivenRegistrations(
            (10, new DateTime(2027, 1, 9, 12, 0, 0)),
            (10, new DateTime(2027, 1, 9, 13, 0, 0)),
            (10, new DateTime(2027, 1, 12, 12, 0, 0)));

        var result = Sut().GetOverview(Owner, 7, SaoPaulo);

        Assert.Equal(
            new[] { "2027-01-08", "2027-01-09", "2027-01-10", "2027-01-11", "2027-01-12", "2027-01-13", "2027-01-14" },
            result.Daily.Select(d => d.Date));
        Assert.Equal(new[] { 0, 2, 0, 0, 1, 0, 0 }, result.Daily.Select(d => d.Registrations));
        Assert.Equal(3, result.PeriodParticipants);
    }

    [Fact]
    public void GetOverview_ShouldGroupByTheLocalDay_AcrossTheMidnightOfTheTimeZone()
    {
        GivenCampaigns(Campaign(10));
        GivenRegistrations(
            (10, new DateTime(2027, 1, 9, 2, 59, 0)),   // 2027-01-08 23:59 local
            (10, new DateTime(2027, 1, 9, 3, 0, 0)),    // 2027-01-09 00:00 local
            (10, new DateTime(2027, 1, 14, 2, 30, 0)),  // 2027-01-13 23:30 local
            (10, new DateTime(2027, 1, 14, 14, 0, 0))); // 2027-01-14 11:00 local

        var series = Series(Sut().GetOverview(Owner, 7, SaoPaulo));

        Assert.Equal(1, series["2027-01-08"]);
        Assert.Equal(1, series["2027-01-09"]);
        Assert.Equal(1, series["2027-01-13"]);
        Assert.Equal(1, series["2027-01-14"]);
    }

    [Fact]
    public void GetOverview_ShouldStartThePeriodAtTheLocalMidnightOfFrom_ConvertedToUtc()
    {
        GivenCampaigns(Campaign(10));

        Sut().GetOverview(Owner, 7, SaoPaulo);

        var expectedStart = new DateTime(2027, 1, 8, 3, 0, 0); // 2027-01-08 00:00 São Paulo
        _clientRepo.Verify(r => r.ListCreatedAtByCampaigns(It.IsAny<IReadOnlyCollection<long>>(), expectedStart), Times.Once);
        _entryRepo.Verify(r => r.SummarizeApprovedCompletionsByType(It.IsAny<IReadOnlyCollection<long>>(), expectedStart), Times.Once);
    }

    [Fact]
    public void GetOverview_ShouldUseTheLocalDateAsToday_WhenUtcIsAlreadyTheNextDay()
    {
        GivenNow(2027, 1, 15, 1); // 2027-01-14 22:00 local
        GivenCampaigns(Campaign(10));
        GivenRegistrations((10, new DateTime(2027, 1, 15, 0, 30, 0))); // 2027-01-14 21:30 local

        var result = Sut().GetOverview(Owner, 7, SaoPaulo);

        Assert.Equal("2027-01-08", result.From);
        Assert.Equal("2027-01-14", result.To);
        Assert.Equal(1, Series(result)["2027-01-14"]);
        Assert.DoesNotContain(result.Daily, d => d.Date == "2027-01-15");
    }

    [Fact]
    public void GetOverview_ShouldUseTheRequestedTimeZoneForTheDays()
    {
        GivenCampaigns(Campaign(10));
        GivenRegistrations((10, new DateTime(2027, 1, 13, 23, 30, 0))); // UTC 13th; Tokyo 14th 08:30; São Paulo 13th 20:30

        var tokyo = Sut().GetOverview(Owner, 7, "Asia/Tokyo");
        var saoPaulo = Sut().GetOverview(Owner, 7, SaoPaulo);

        Assert.Equal("Asia/Tokyo", tokyo.Timezone);
        Assert.Equal(1, Series(tokyo)["2027-01-14"]);
        Assert.Equal(1, Series(saoPaulo)["2027-01-13"]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Not/AZone")]
    public void GetOverview_ShouldFallBackToSaoPaulo_WhenTheTimeZoneIsMissingOrUnknown(string timeZone)
    {
        GivenCampaigns(Campaign(10));

        var result = Sut().GetOverview(Owner, 7, timeZone);

        Assert.Equal(SaoPaulo, result.Timezone);
        Assert.Equal("2027-01-14", result.To);
    }

    [Fact]
    public void GetOverview_ShouldIgnoreRegistrationsOutsideThePeriod_InTheSeriesAndThePeriodCount()
    {
        GivenCampaigns(Campaign(10));
        GivenRegistrations(
            (10, new DateTime(2027, 1, 8, 2, 0, 0)),   // 2027-01-07 23:00 local, before from
            (10, new DateTime(2027, 1, 10, 12, 0, 0)),
            (10, new DateTime(2027, 1, 15, 4, 0, 0))); // 2027-01-15 01:00 local, after today

        var result = Sut().GetOverview(Owner, 7, SaoPaulo);

        Assert.Equal(1, result.PeriodParticipants);
        Assert.Equal(1, result.Daily.Sum(d => d.Registrations));
        Assert.Equal(1, Assert.Single(result.TopCampaigns).PeriodParticipants);
    }

    // ---------- readable owners ----------

    [Fact]
    public void GetOverview_ShouldReadTheCampaignsOfEveryReadableOwner()
    {
        _access.Setup(a => a.ReadableOwnerIds(Member)).Returns(new List<long> { Member, Owner });
        GivenCampaigns(Campaign(10), Campaign(11));
        GivenTotals((10, 4, 20), (11, 1, 5));

        var result = Sut().GetOverview(Member, 7, SaoPaulo);

        _campaignRepo.Verify(r => r.ListSummariesByOwners(
            It.Is<IReadOnlyCollection<long>>(o => o.Count == 2 && o.Contains(Member) && o.Contains(Owner))), Times.Once);
        Assert.Equal(2, result.Totals.Campaigns);
        Assert.Equal(5, result.Totals.Participants);
        Assert.Equal(new long[] { 10, 11 }, result.TopCampaigns.Select(c => c.CampaignId));
        _clientRepo.Verify(r => r.SummarizeByCampaigns(
            It.Is<IReadOnlyCollection<long>>(ids => ids.Count == 2 && ids.Contains(10) && ids.Contains(11))), Times.Once);
    }

    [Fact]
    public void GetOverview_ShouldNotShowTheCampaignsOfTheOwner_ToAStranger()
    {
        GivenCampaigns(Campaign(10), Campaign(11));
        GivenTotals((10, 4, 20), (11, 1, 5));

        var result = Sut().GetOverview(Stranger, 7, SaoPaulo);

        _access.Verify(a => a.ReadableOwnerIds(Stranger), Times.Once);
        Assert.Equal(0, result.Totals.Campaigns);
        Assert.Equal(0, result.Totals.Participants);
        Assert.Empty(result.TopCampaigns);
        _clientRepo.Verify(r => r.SummarizeByCampaigns(It.IsAny<IReadOnlyCollection<long>>()), Times.Never);
    }

    // ---------- totals ----------

    [Fact]
    public void GetOverview_ShouldSumTheTotalsOfTheCampaigns()
    {
        GivenCampaigns(Campaign(10, status: 2, views: 100), Campaign(11, status: 1, views: 30), Campaign(12, status: 2, views: 5));
        GivenTotals((10, 4, 20), (12, 3, 7)); // campaign 11 has no valid participants
        _referralRepo.Setup(r => r.CountByCampaigns(It.IsAny<IReadOnlyCollection<long>>())).Returns(6);

        var totals = Sut().GetOverview(Owner, 30, SaoPaulo).Totals;

        Assert.Equal(3, totals.Campaigns);
        Assert.Equal(2, totals.ActiveCampaigns);
        Assert.Equal(7, totals.Participants);
        Assert.Equal(27, totals.Points);
        Assert.Equal(6, totals.Referrals);
        Assert.Equal(135, totals.Views);
    }

    [Fact]
    public void GetOverview_ShouldTakeTheTotalsFromTheValidParticipantsQuery_NotFromThePeriod()
    {
        // the summary query excludes the disqualified (repository); the service must not recount from the registrations
        GivenCampaigns(Campaign(10));
        GivenTotals((10, 2, 9));
        GivenRegistrations((10, new DateTime(2027, 1, 10, 12, 0, 0)));

        var result = Sut().GetOverview(Owner, 7, SaoPaulo);

        Assert.Equal(2, result.Totals.Participants);
        Assert.Equal(9, result.Totals.Points);
        Assert.Equal(1, result.PeriodParticipants);
        var top = Assert.Single(result.TopCampaigns);
        Assert.Equal(2, top.TotalParticipants);
        Assert.Equal(1, top.PeriodParticipants);
    }

    // ---------- entry types ----------

    [Fact]
    public void GetOverview_ShouldReturnTheEntryTypesOfTheApprovedCompletionsQuery()
    {
        GivenCampaigns(Campaign(10));
        GivenEntryTypes((6, 3, 9, 2, 1));

        var row = Assert.Single(Sut().GetOverview(Owner, 7, SaoPaulo).EntryTypes);

        Assert.Equal(6, row.EntryType);
        Assert.Equal(3, row.Completions);
        Assert.Equal(9, row.Points);
        Assert.Equal(2, row.Participants);
        Assert.Equal(1, row.Campaigns);
    }

    [Fact]
    public void GetOverview_ShouldOrderEntryTypesByCompletionsThenPointsThenType()
    {
        GivenCampaigns(Campaign(10));
        GivenEntryTypes(
            (7, 5, 10, 1, 1),
            (1, 9, 9, 1, 1),
            (8, 5, 20, 1, 1),
            (4, 5, 10, 1, 1));

        var result = Sut().GetOverview(Owner, 7, SaoPaulo);

        Assert.Equal(new[] { 1, 8, 4, 7 }, result.EntryTypes.Select(e => e.EntryType));
    }

    // ---------- top campaigns ----------

    [Fact]
    public void GetOverview_ShouldOrderTheTopByPeriodThenTotalThenId_AndKeepOnly5()
    {
        GivenCampaigns(Campaign(10), Campaign(11), Campaign(12), Campaign(13), Campaign(14), Campaign(15), Campaign(16));
        GivenTotals((10, 50, 0), (11, 3, 0), (12, 8, 0), (13, 8, 0), (14, 2, 0), (15, 1, 0), (16, 8, 0));
        var day = new DateTime(2027, 1, 10, 12, 0, 0);
        GivenRegistrations(
            (11, day), (11, day), (11, day),     // 11: 3 in the period
            (12, day), (13, day), (16, day),     // 12, 13, 16: 1 each, total 8 → by id
            (14, day));                          // 14: 1, total 2
        // 10: 0 in the period, total 50; 15: 0, total 1

        var top = Sut().GetOverview(Owner, 7, SaoPaulo).TopCampaigns;

        Assert.Equal(DashboardOverviewService.TOP_CAMPAIGNS, top.Count);
        Assert.Equal(new long[] { 11, 12, 13, 16, 14 }, top.Select(c => c.CampaignId));
        Assert.Equal(3, top[0].PeriodParticipants);
        Assert.Equal(3, top[0].TotalParticipants);
        Assert.Equal("Campanha 11", top[0].Title);
        Assert.Equal("campanha-11", top[0].Slug);
        Assert.Equal(2, top[0].Status);
    }

    [Fact]
    public void GetOverview_ShouldListCampaignsWithoutParticipants_InTheTop()
    {
        GivenCampaigns(Campaign(21, status: 1), Campaign(20, status: 1));

        var top = Sut().GetOverview(Owner, 7, SaoPaulo).TopCampaigns;

        Assert.Equal(new long[] { 20, 21 }, top.Select(c => c.CampaignId));
        Assert.All(top, c => Assert.Equal(0, c.PeriodParticipants));
        Assert.All(top, c => Assert.Equal(0, c.TotalParticipants));
    }

    // ---------- account without campaigns ----------

    [Fact]
    public void GetOverview_ShouldReturnZeros_WhenTheAccountHasNoCampaigns()
    {
        var result = Sut().GetOverview(Owner, 30, SaoPaulo);

        Assert.True(result.Sucesso);
        Assert.Equal(30, result.Days);
        Assert.Equal(30, result.Daily.Count);
        Assert.All(result.Daily, d => Assert.Equal(0, d.Registrations));
        Assert.Equal(0, result.PeriodParticipants);
        Assert.Equal(0, result.Totals.Campaigns);
        Assert.Equal(0, result.Totals.ActiveCampaigns);
        Assert.Equal(0, result.Totals.Participants);
        Assert.Equal(0, result.Totals.Points);
        Assert.Equal(0, result.Totals.Referrals);
        Assert.Equal(0, result.Totals.Views);
        Assert.Empty(result.EntryTypes);
        Assert.Empty(result.TopCampaigns);
        _clientRepo.Verify(r => r.SummarizeByCampaigns(It.IsAny<IReadOnlyCollection<long>>()), Times.Never);
        _clientRepo.Verify(r => r.ListCreatedAtByCampaigns(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<DateTime>()), Times.Never);
        _entryRepo.Verify(r => r.SummarizeApprovedCompletionsByType(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<DateTime>()), Times.Never);
        _referralRepo.Verify(r => r.CountByCampaigns(It.IsAny<IReadOnlyCollection<long>>()), Times.Never);
    }

    [Fact]
    public void GetOverview_ShouldTolerateNullResultsFromTheRepositories()
    {
        _campaignRepo.Setup(r => r.ListSummariesByOwners(It.IsAny<IReadOnlyCollection<long>>()))
            .Returns((IList<(long, string, string, int, long)>)null);

        var result = Sut().GetOverview(Owner, 7, SaoPaulo);

        Assert.Equal(0, result.Totals.Campaigns);
        Assert.Equal(7, result.Daily.Count);
    }
}
