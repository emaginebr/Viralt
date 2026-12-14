/**
 * Dashboard Types — account overview of the panel (feature 018, `GET api/Dashboard/overview`,
 * specs/018-payment-wizard-dashboard/contracts/api-dashboard.md). Every readable campaign (own and
 * teams); no participant personal data.
 */

/** Periods accepted by the endpoint (any other value → 400 `INVALID_PERIOD`). */
export type DashboardPeriod = 7 | 30 | 90;

export const DASHBOARD_PERIODS: readonly DashboardPeriod[] = [7, 30, 90];

export const DEFAULT_DASHBOARD_PERIOD: DashboardPeriod = 30;

/** Whole-history totals of the readable campaigns. */
export interface DashboardTotals {
  campaigns: number;
  /** Published campaigns (status 2). */
  activeCampaigns: number;
  /** Participants that are not disqualified. */
  participants: number;
  points: number;
  referrals: number;
  views: number;
}

/** New participants of one day (`yyyy-MM-dd` in the time zone), zeros included. */
export interface DashboardDailyRegistration {
  date: string;
  registrations: number;
}

/** Approved completions of one entry action type in the period. */
export interface DashboardEntryTypePerformance {
  /** `EntryActionType` value. */
  entryType: number;
  completions: number;
  points: number;
  /** Distinct participants. */
  participants: number;
  /** Distinct campaigns with this type completed. */
  campaigns: number;
}

/** Campaign of the ranking (top 5 by new participants in the period). */
export interface DashboardTopCampaign {
  campaignId: number;
  title: string;
  slug: string | null;
  status: number;
  periodParticipants: number;
  totalParticipants: number;
}

/** Answer of `GET api/Dashboard/overview?days=&tz=`. */
export interface DashboardOverview {
  days: number;
  /** Effective IANA time zone. */
  timezone: string;
  /** `yyyy-MM-dd`, first day of the period. */
  from: string;
  /** `yyyy-MM-dd`, today in the time zone. */
  to: string;
  totals: DashboardTotals;
  periodParticipants: number;
  daily: DashboardDailyRegistration[];
  entryTypes: DashboardEntryTypePerformance[];
  topCampaigns: DashboardTopCampaign[];
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
}
