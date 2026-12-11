export interface CampaignAnalytics {
  totalParticipants: number;
  totalEntries: number;
  totalViews: number;
  conversionRate: number;
  referralCount: number;
}

/** Registrations of one calendar day (campaign timezone), `date` = `YYYY-MM-DD`. */
export interface DailyRegistration {
  date: string;
  registrations: number;
}

/** Totals of one task (entry method) of the campaign. */
export interface EntryPerformance {
  entryId: number;
  title: string;
  entryType: number;
  completions: number;
  points: number;
  participants: number;
}

/**
 * `GET api/Campaign/performance/{campaignId}` (feature 015, contracts/api-performance.md).
 * Without participants: `from`/`to` null, `daily` empty, `totalParticipants` 0.
 */
export interface CampaignPerformance {
  campaignId: number;
  timezone: string;
  from: string | null;
  to: string | null;
  totalParticipants: number;
  daily: DailyRegistration[];
  entries: EntryPerformance[];
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
}

export interface DashboardAnalytics {
  activeCampaigns: number;
  totalParticipantsAll: number;
  totalEntriesAll: number;
}
