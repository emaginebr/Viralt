using Viralt.DTO.Dashboard;

namespace Viralt.Domain.Interfaces.Services;

/// <summary>Account overview (feature 018, <c>GET api/Dashboard/overview</c>).</summary>
public interface IDashboardOverviewService
{
    /// <summary>
    /// Overview of the campaigns readable by <paramref name="userId"/> (own and teams) for the last
    /// <paramref name="days"/> days (7, 30 or 90; otherwise <c>DomainValidationException</c> with code
    /// <c>INVALID_PERIOD</c>) in the time zone <paramref name="timeZoneId"/> (invalid/blank → default).
    /// </summary>
    DashboardOverviewInfo GetOverview(long userId, int days, string timeZoneId);
}
