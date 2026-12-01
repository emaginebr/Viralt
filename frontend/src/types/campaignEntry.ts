/** Campaign entry types — entry actions ("CampaignEntry" on the backend) */

/** Entry action as edited by the panel (admin GraphQL `campaignById { campaignEntries }` / REST). */
export interface EntryMethod {
  entryId: number;
  campaignId: number;
  /** `EntryActionType` (see `Services/entryActionCatalog.ts`) */
  entryType: number;
  /** Label shown to the participant */
  title: string;
  /** Points earned when completed */
  entries: number;
  daily: boolean;
  mandatory: boolean;
  /** 0 = available from the start */
  unlockAfterPoints: number;
  sortOrder: number;
  targetUrl: string | null;
  icon: string | null;
}

/**
 * Data required to create an entry action (REST `POST api/CampaignEntry/insert`, body
 * `CampaignEntryDefinitionInfo`). `icon` may be empty: the API fills `visit-page` for VisitPage.
 */
export interface EntryMethodInsertInfo {
  campaignId: number;
  entryType: number;
  title: string;
  entries: number;
  daily: boolean;
  mandatory: boolean;
  /** 0 = available from the start; must be 0 when `mandatory` */
  unlockAfterPoints: number;
  sortOrder: number;
  targetUrl: string | null;
  icon: string | null;
}

/** Data required to update an entry action (REST `POST api/CampaignEntry/update`). */
export interface EntryMethodUpdateInfo extends EntryMethodInsertInfo {
  entryId: number;
}

/** One item of `POST api/CampaignEntry/reorder` (`CampaignEntryReorderInfo`). */
export interface EntryMethodReorderItem {
  entryId: number;
  sortOrder: number;
}

/** Insert/update result: the saved entry action, or `sucesso: false` with `mensagem`/`erros`. */
export interface EntryMethodGetResult {
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
  entryMethod: EntryMethod | null;
}

/** Status-only result (reorder, delete). */
export interface EntryMethodStatusResult {
  sucesso: boolean;
  mensagem: string | null;
  erros?: string[] | null;
}

/** Entry action as shown by the public page / widget (mapped from GraphQL `campaignEntries`). */
export interface EntryMethodData {
  /** `CampaignEntry.entryId` */
  entryMethodId: number;
  title: string;
  /** `CampaignEntry.instructions`, falling back to `entryLabel` */
  description: string | null;
  /** Entries earned when completed (`CampaignEntry.entries`) */
  points: number;
  entryType: number;
  icon: string | null;
  /** `CampaignEntry.targetUrl` */
  url: string | null;
  /** Can be completed once per day (campaign timezone) */
  daily: boolean;
  /** Must be completed before the non-mandatory actions */
  mandatory: boolean;
  /** Total points required before the action unlocks (0 = from the start) */
  unlockAfterPoints: number;
  sortOrder: number;
}

/** Entry action being edited in the campaign builder (in memory, data-model §5). */
export interface EntryMethodFormItem {
  /** Local id (React key) */
  key: string;
  /** Set when already saved */
  entryId?: number;
  entryType: number;
  title: string;
  /** Points */
  entries: number;
  daily: boolean;
  mandatory: boolean;
  unlockAfterPoints: number;
  targetUrl: string;
}
