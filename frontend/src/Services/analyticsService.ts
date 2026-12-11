import { graphqlQuery, GRAPHQL_ADMIN } from './graphqlClient';
import { getApiUrl, getHeaders, handleUnauthorized, panelError, readApiError } from './apiHelpers';
import type { CampaignAnalytics, CampaignPerformance, DashboardAnalytics } from '../types/analytics';

const CAMPAIGN_API = `${getApiUrl()}/api/Campaign`;

/** Analytics Service — Authenticated API operations for analytics data */
class AnalyticsService {

  private async handleResponse<T>(response: Response): Promise<T> {
    if (response.status === 401) {
      handleUnauthorized();
      throw new Error('Unauthorized');
    }
    if (!response.ok) {
      throw panelError(await readApiError(response));
    }
    return response.json();
  }

  /** Get analytics for a specific campaign */
  async getCampaignAnalytics(campaignId: number): Promise<CampaignAnalytics> {
    const query = `
      query GetCampaignAnalytics($campaignId: Long!) {
        campaignAnalytics(campaignId: $campaignId) {
          totalParticipants
          totalEntries
          totalViews
          conversionRate
          referralCount
        }
      }
    `;
    const data = await graphqlQuery<{ campaignAnalytics: CampaignAnalytics }>(
      GRAPHQL_ADMIN, query, { campaignId }, true
    );
    return data.campaignAnalytics;
  }

  /**
   * Registrations per day and totals per task of a campaign of the owner (feature 015,
   * `GET api/Campaign/performance/{campaignId}`). 404 (other owner / missing) throws `ApiError`.
   */
  async getCampaignPerformance(campaignId: number): Promise<CampaignPerformance> {
    const response = await fetch(`${CAMPAIGN_API}/performance/${campaignId}`, { headers: getHeaders(true) });
    return this.handleResponse<CampaignPerformance>(response);
  }

  /** Get dashboard-level analytics (all campaigns) */
  async getDashboardAnalytics(): Promise<DashboardAnalytics> {
    const query = `
      query GetDashboardAnalytics {
        dashboardAnalytics {
          activeCampaigns
          totalParticipantsAll
          totalEntriesAll
        }
      }
    `;
    const data = await graphqlQuery<{ dashboardAnalytics: DashboardAnalytics }>(
      GRAPHQL_ADMIN, query, {}, true
    );
    return data.dashboardAnalytics;
  }
}

export const analyticsService = new AnalyticsService();
export default AnalyticsService;
