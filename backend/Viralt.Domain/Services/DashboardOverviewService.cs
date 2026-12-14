using System.Globalization;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.DTO.Campaign;
using Viralt.DTO.Dashboard;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

/// <summary>
/// Feature 018 (research R5). Aggregates every campaign of the readable owners (<see cref="IAccessService.ReadableOwnerIds"/>)
/// with grouped repository queries. Counting rules of feature 015: disqualified participants are never counted and only
/// approved completions score. The period goes from today − (days − 1) to today in the time zone, zero days included.
/// </summary>
public class DashboardOverviewService : IDashboardOverviewService
{
    public const int PUBLISHED_STATUS = 2;
    public const int TOP_CAMPAIGNS = 5;
    public const string DATE_FORMAT = "yyyy-MM-dd";
    public const string INVALID_PERIOD = "INVALID_PERIOD";

    private static readonly int[] ValidDays = { 7, 30, 90 };

    private readonly ICampaignRepository<Campaign> _campaignRepository;
    private readonly IClientRepository<Client> _clientRepository;
    private readonly ICampaignEntryRepository<CampaignEntry> _entryRepository;
    private readonly IReferralRepository<Referral> _referralRepository;
    private readonly IAccessService _access;
    private readonly TimeProvider _timeProvider;

    public DashboardOverviewService(
        ICampaignRepository<Campaign> campaignRepository,
        IClientRepository<Client> clientRepository,
        ICampaignEntryRepository<CampaignEntry> entryRepository,
        IReferralRepository<Referral> referralRepository,
        IAccessService access,
        TimeProvider timeProvider = null)
    {
        _campaignRepository = campaignRepository;
        _clientRepository = clientRepository;
        _entryRepository = entryRepository;
        _referralRepository = referralRepository;
        _access = access;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public DashboardOverviewInfo GetOverview(long userId, int days, string timeZoneId)
    {
        if (!ValidDays.Contains(days))
            throw new DomainValidationException("Período inválido. Use 7, 30 ou 90 dias.", null, INVALID_PERIOD);

        var timeZone = CampaignTimeZone.ResolveTimeZone(timeZoneId);
        var today = CampaignTimeZone.LocalDate(DbClock.UtcNow(_timeProvider), timeZone);
        var from = today.AddDays(-(days - 1));
        var fromUtc = LocalStartToUtc(from, timeZone);

        var owners = _access.ReadableOwnerIds(userId);
        var campaigns = (_campaignRepository.ListSummariesByOwners(owners)
                         ?? new List<(long CampaignId, string Title, string Slug, int Status, long ViewCount)>()).ToList();
        var ids = campaigns.Select(c => c.CampaignId).ToList();

        var result = new DashboardOverviewInfo
        {
            Days = days,
            Timezone = timeZone.Id,
            From = Format(from),
            To = Format(today)
        };

        var perDay = new Dictionary<DateOnly, int>();
        var periodByCampaign = new Dictionary<long, int>();
        var totalByCampaign = new Dictionary<long, int>();

        if (ids.Count > 0)
        {
            var clientTotals = _clientRepository.SummarizeByCampaigns(ids) ?? new List<(long CampaignId, int Participants, long Points)>();
            foreach (var t in clientTotals)
                totalByCampaign[t.CampaignId] = t.Participants;

            result.Totals.Participants = clientTotals.Sum(t => t.Participants);
            result.Totals.Points = clientTotals.Sum(t => t.Points);
            result.Totals.Referrals = _referralRepository.CountByCampaigns(ids);

            foreach (var (campaignId, createdAt) in _clientRepository.ListCreatedAtByCampaigns(ids, fromUtc)
                                                    ?? new List<(long CampaignId, DateTime CreatedAt)>())
            {
                var day = CampaignTimeZone.LocalDate(createdAt, timeZone);
                if (day < from || day > today)
                    continue;
                perDay[day] = perDay.GetValueOrDefault(day) + 1;
                periodByCampaign[campaignId] = periodByCampaign.GetValueOrDefault(campaignId) + 1;
                result.PeriodParticipants++;
            }

            result.EntryTypes = (_entryRepository.SummarizeApprovedCompletionsByType(ids, fromUtc)
                                 ?? new List<(int EntryType, int Completions, long Points, int Participants, int Campaigns)>())
                .Select(s => new EntryTypePerformanceInfo
                {
                    EntryType = s.EntryType,
                    Completions = s.Completions,
                    Points = s.Points,
                    Participants = s.Participants,
                    Campaigns = s.Campaigns
                })
                .OrderByDescending(e => e.Completions)
                .ThenByDescending(e => e.Points)
                .ThenBy(e => e.EntryType)
                .ToList();
        }

        result.Totals.Campaigns = campaigns.Count;
        result.Totals.ActiveCampaigns = campaigns.Count(c => c.Status == PUBLISHED_STATUS);
        result.Totals.Views = campaigns.Sum(c => c.ViewCount);

        var daily = new List<DailyRegistrationInfo>(days);
        for (var day = from; day <= today; day = day.AddDays(1))
            daily.Add(new DailyRegistrationInfo { Date = Format(day), Registrations = perDay.GetValueOrDefault(day) });
        result.Daily = daily;

        result.TopCampaigns = campaigns
            .Select(c => new TopCampaignInfo
            {
                CampaignId = c.CampaignId,
                Title = c.Title,
                Slug = c.Slug,
                Status = c.Status,
                PeriodParticipants = periodByCampaign.GetValueOrDefault(c.CampaignId),
                TotalParticipants = totalByCampaign.GetValueOrDefault(c.CampaignId)
            })
            .OrderByDescending(c => c.PeriodParticipants)
            .ThenByDescending(c => c.TotalParticipants)
            .ThenBy(c => c.CampaignId)
            .Take(TOP_CAMPAIGNS)
            .ToList();

        return result;
    }

    /// <summary>UTC wall-clock (no Kind) of 00:00 of the local day.</summary>
    private static DateTime LocalStartToUtc(DateOnly day, TimeZoneInfo timeZone)
    {
        var local = DateTime.SpecifyKind(day.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);
        if (timeZone.IsInvalidTime(local))
            local = local.AddHours(1);
        return DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeToUtc(local, timeZone), DateTimeKind.Unspecified);
    }

    private static string Format(DateOnly day) => day.ToString(DATE_FORMAT, CultureInfo.InvariantCulture);
}
