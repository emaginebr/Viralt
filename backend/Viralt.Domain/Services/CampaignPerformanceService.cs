using System.Globalization;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

/// <summary>
/// Feature 015 (research R1–R3). Daily series: registration dates of the valid (not disqualified)
/// participants converted to the campaign time zone and grouped in memory, every day from
/// <c>from</c> to <c>to</c> with zeros:
/// <list type="bullet">
/// <item><c>from</c> = earliest of the local start of the campaign and the first registration (no start: the first registration);</item>
/// <item><c>to</c> = earliest of the local end of the campaign and today (no end: today), never before the last registration;</item>
/// <item>no registration → empty series; at most <see cref="MAX_DAYS"/> days (the last ones).</item>
/// </list>
/// Entries: every current entry of the campaign joined to its approved completions (zeros when none),
/// ordered by completions desc → points desc → sort order → id.
/// </summary>
public class CampaignPerformanceService : ICampaignPerformanceService
{
    public const int MAX_DAYS = 366;
    public const string DATE_FORMAT = "yyyy-MM-dd";

    private readonly ICampaignRepository<Campaign> _campaignRepository;
    private readonly IClientRepository<Client> _clientRepository;
    private readonly ICampaignEntryRepository<CampaignEntry> _entryRepository;
    private readonly TimeProvider _timeProvider;
    private readonly IAccessService _access;

    /// <param name="access">Access by level (feature 016); without it, owner only (no team).</param>
    public CampaignPerformanceService(
        ICampaignRepository<Campaign> campaignRepository,
        IClientRepository<Client> clientRepository,
        ICampaignEntryRepository<CampaignEntry> entryRepository,
        TimeProvider timeProvider = null,
        IAccessService access = null)
    {
        _campaignRepository = campaignRepository;
        _clientRepository = clientRepository;
        _entryRepository = entryRepository;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _access = access ?? AccessService.OwnerOnly(campaignRepository);
    }

    public CampaignPerformanceInfo Get(long campaignId, long userId)
    {
        // Read level (feature 016): any member of the owner's team; no access → null (404).
        var campaign = _campaignRepository.GetById(campaignId);
        if (_access.GetCampaignRole(campaign, userId) == Viralt.DTO.Access.BrandRole.None)
            return null;

        var timeZone = CampaignTimeZone.ResolveTimeZone(campaign.Timezone);
        var registrations = (_clientRepository.ListCreatedAtByCampaign(campaignId) ?? new List<DateTime>())
            .Select(createdAt => CampaignTimeZone.LocalDate(createdAt, timeZone))
            .ToList();

        var result = new CampaignPerformanceInfo
        {
            CampaignId = campaign.CampaignId,
            Timezone = timeZone.Id,
            TotalParticipants = registrations.Count,
            Entries = BuildEntries(campaignId)
        };
        FillDaily(result, campaign, timeZone, registrations);
        return result;
    }

    private void FillDaily(CampaignPerformanceInfo result, Campaign campaign, TimeZoneInfo timeZone, List<DateOnly> registrations)
    {
        if (registrations.Count == 0)
            return;

        var first = registrations.Min();
        var last = registrations.Max();
        var today = CampaignTimeZone.LocalDate(DbClock.UtcNow(_timeProvider), timeZone);

        var from = first;
        if (campaign.StartTime.HasValue)
        {
            var start = CampaignTimeZone.LocalDate(campaign.StartTime.Value, timeZone);
            if (start < from)
                from = start;
        }

        var to = today;
        if (campaign.EndTime.HasValue)
        {
            var end = CampaignTimeZone.LocalDate(campaign.EndTime.Value, timeZone);
            if (end < to)
                to = end;
        }
        if (to < last)
            to = last;

        if (from > to)
            return;
        if (to.DayNumber - from.DayNumber + 1 > MAX_DAYS)
            from = to.AddDays(-(MAX_DAYS - 1));

        var perDay = registrations
            .GroupBy(d => d)
            .ToDictionary(g => g.Key, g => g.Count());

        var daily = new List<DailyRegistrationInfo>(to.DayNumber - from.DayNumber + 1);
        for (var day = from; day <= to; day = day.AddDays(1))
        {
            daily.Add(new DailyRegistrationInfo
            {
                Date = Format(day),
                Registrations = perDay.TryGetValue(day, out var count) ? count : 0
            });
        }

        result.From = Format(from);
        result.To = Format(to);
        result.Daily = daily;
    }

    private IList<EntryPerformanceInfo> BuildEntries(long campaignId)
    {
        var summary = (_entryRepository.SummarizeApprovedCompletions(campaignId)
                       ?? new List<(long EntryId, int Completions, long Points, int Participants)>())
            .ToDictionary(s => s.EntryId);

        return (_entryRepository.ListEntries(campaignId) ?? Enumerable.Empty<CampaignEntry>())
            .Select(entry =>
            {
                summary.TryGetValue(entry.EntryId, out var stats);
                return new
                {
                    entry.SortOrder,
                    Info = new EntryPerformanceInfo
                    {
                        EntryId = entry.EntryId,
                        Title = entry.Title,
                        EntryType = entry.EntryType,
                        Completions = stats.Completions,
                        Points = stats.Points,
                        Participants = stats.Participants
                    }
                };
            })
            .OrderByDescending(x => x.Info.Completions)
            .ThenByDescending(x => x.Info.Points)
            .ThenBy(x => x.SortOrder)
            .ThenBy(x => x.Info.EntryId)
            .Select(x => x.Info)
            .ToList();
    }

    private static string Format(DateOnly day) => day.ToString(DATE_FORMAT, CultureInfo.InvariantCulture);
}
