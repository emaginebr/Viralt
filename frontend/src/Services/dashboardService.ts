import { getApiUrl, getHeaders, handleUnauthorized, panelError, readApiError } from './apiHelpers';
import type { DashboardOverview, DashboardPeriod } from '../types/dashboard';

const DASHBOARD_API = `${getApiUrl()}/api/Dashboard`;

/** IANA time zone of the browser (empty when the runtime does not expose it: the API uses its default). */
export const browserTimeZone = (): string => {
  try {
    return Intl.DateTimeFormat().resolvedOptions().timeZone ?? '';
  } catch {
    return '';
  }
};

/** Dashboard Service — account overview of the panel (feature 018). */
class DashboardService {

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

  /**
   * Totals, new participants per day, return per entry type and top campaigns of every readable
   * campaign in the last `days` days, in the browser time zone (`tz`).
   */
  async getOverview(days: DashboardPeriod, tz: string = browserTimeZone()): Promise<DashboardOverview> {
    const params = new URLSearchParams({ days: String(days) });
    if (tz) params.set('tz', tz);
    const response = await fetch(`${DASHBOARD_API}/overview?${params.toString()}`, { headers: getHeaders(true) });
    return normalizeOverview(await this.handleResponse<Partial<DashboardOverview> | null>(response));
  }
}

/** Rejects an answer without totals and fills missing lists, so the page never reads `undefined`. */
const normalizeOverview = (data: Partial<DashboardOverview> | null): DashboardOverview => {
  if (!data || typeof data !== 'object' || !data.totals || typeof data.totals !== 'object') {
    throw new Error('Invalid dashboard overview');
  }
  return {
    sucesso: data.sucesso ?? true,
    mensagem: data.mensagem ?? null,
    erros: data.erros ?? null,
    days: data.days ?? 30,
    timezone: data.timezone ?? '',
    from: data.from ?? '',
    to: data.to ?? '',
    totals: data.totals,
    periodParticipants: data.periodParticipants ?? 0,
    daily: Array.isArray(data.daily) ? data.daily : [],
    entryTypes: Array.isArray(data.entryTypes) ? data.entryTypes : [],
    topCampaigns: Array.isArray(data.topCampaigns) ? data.topCampaigns : [],
  };
};

export const dashboardService = new DashboardService();
export default DashboardService;
