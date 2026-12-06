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
  /** Question (7), wallet network (22) or event title (49) */
  entryLabel?: string | null;
  /**
   * Secret code (8). Private: only the organizer REST `api/CampaignEntry` returns it (never the
   * GraphQL schemas), so it is `null` when the entry was read through GraphQL.
   */
  entryValue?: string | null;
  /** Instruction (6) or the hint shown above the code field (8) */
  instructions?: string | null;
  /** Event start (49): UTC `timestamp without time zone` (no `Z`) */
  eventStartAt?: string | null;
  /** Event end (49): UTC `timestamp without time zone` (no `Z`) */
  eventEndAt?: string | null;
}

/** Fields of the answer actions (feature 008, data-model §2), sent with every insert/update. */
export interface EntryMethodAnswerFields {
  entryLabel?: string | null;
  /** Secret code (8): sent as typed (a code with spaces at the ends is refused by the API) */
  entryValue?: string | null;
  instructions?: string | null;
  /** UTC, ISO without `Z` */
  eventStartAt?: string | null;
  /** UTC, ISO without `Z` */
  eventEndAt?: string | null;
}

/**
 * Data required to create an entry action (REST `POST api/CampaignEntry/insert`, body
 * `CampaignEntryDefinitionInfo`). `icon` may be empty: the API fills `visit-page` for VisitPage.
 */
export interface EntryMethodInsertInfo extends EntryMethodAnswerFields {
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

/** `GET api/CampaignEntry/list/{campaignId}` result (organizer, with the secret code). */
export interface EntryMethodListResult {
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
  entryMethods: EntryMethod[];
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
  /** Question (7), wallet network (22) or event title (49). Never the secret code. */
  entryLabel?: string | null;
  /** Instruction (6) or code hint (8) */
  instructions?: string | null;
  /** Event start (49): UTC `timestamp without time zone` (no `Z`) */
  eventStartAt?: string | null;
  /** Event end (49): UTC `timestamp without time zone` (no `Z`) */
  eventEndAt?: string | null;
}

/**
 * Refusal codes of `POST api/Public/complete-entry` (HTTP 200, `sucesso: false`). The codes of the
 * answer actions (feature 008) are in upper case; the older ones stay in lower case.
 */
export type EntryCompletionCode =
  | 'invalid_request'
  | 'client_not_found'
  | 'entry_not_found'
  | 'campaign_closed'
  | 'entry_type_unavailable'
  | 'mandatory_pending'
  | 'locked'
  | 'already_completed'
  | 'already_completed_today'
  | 'WRONG_CODE'
  | 'TOO_MANY_ATTEMPTS'
  | 'INVALID_ANSWER'
  | 'INVALID_WALLET';

/** What the card needs to know after a completion request (success, refusal code or network failure). */
export interface EntryCompletionOutcome {
  ok: boolean;
  /** Refusal code (`sucesso: false`) */
  code?: EntryCompletionCode | string | null;
  /** `TOO_MANY_ATTEMPTS`: seconds until the next attempt is accepted */
  retryAfterSeconds?: number | null;
  /** The request failed (network, HTTP 5xx) */
  network?: boolean;
  /** HTTP 429: rate limit `entry` of complete-entry (30/min per IP) */
  rateLimited?: boolean;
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
  /** Question (7), network (22) or event title (49); '' = empty */
  entryLabel?: string;
  /** Secret code (8), as typed; '' = empty */
  entryValue?: string;
  /** Instruction (6) or code hint (8); '' = empty */
  instructions?: string;
  /** Event start (49): `datetime-local` value (wall time in the campaign timezone); '' = empty */
  eventStartAt?: string;
  /** Event end (49): `datetime-local` value (wall time in the campaign timezone); '' = empty */
  eventEndAt?: string;
}
