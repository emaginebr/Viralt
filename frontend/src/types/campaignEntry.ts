/** Campaign entry types — entry actions ("CampaignEntry" on the backend) */

/** Kind of a survey question (46): free text, one option or several options. */
export type EntrySurveyQuestionKind = 'text' | 'single' | 'multiple';

/** Survey question kinds, in the builder order. */
export const ENTRY_SURVEY_QUESTION_KINDS: readonly EntrySurveyQuestionKind[] = ['text', 'single', 'multiple'];

/** One option of a `single`/`multiple` question (2 to 10 per question; `text` up to 100). */
export interface EntrySurveyOption {
  /** 1–20 characters `[A-Za-z0-9_-]`, unique in the question */
  id: string;
  text: string;
}

/** One survey question (1 to 10 per survey; `text` up to 300). */
export interface EntrySurveyQuestion {
  /** 1–20 characters `[A-Za-z0-9_-]`, unique in the survey */
  id: string;
  text: string;
  kind: EntrySurveyQuestionKind;
  required: boolean;
  /** Empty for `text` questions */
  options: EntrySurveyOption[];
}

/**
 * Survey definition (46): REST `survey` (`EntrySurveyInfo`) and GraphQL `surveyData` (the
 * `campaign_entries.survey_data` JSON, parsed by the services).
 */
export interface EntrySurvey {
  questions: EntrySurveyQuestion[];
}

/** One answer sent to `complete-entry` (`EntrySurveyAnswerInput`): `text` for text questions, `optionIds` otherwise. */
export interface EntrySurveyAnswerInput {
  questionId: string;
  text?: string | null;
  optionIds?: string[] | null;
}

/** Fields of the level 3 actions (feature 009, data-model §campaign_entries). */
export interface EntryMethodLevel3Fields {
  /** Referral (3): max referrals that earn points (1–1000); `null` = no limit */
  referralLimit?: number | null;
  /** Loyalty bonus (47): min previous campaigns of the same organizer (1–10; `null` → 1) */
  minPreviousCampaigns?: number | null;
  /** Survey (46) definition */
  survey?: EntrySurvey | null;
  /** Instagram tag friends (55, feature 011): minimum friends to tag, 1–5; `null` for every other type */
  minMentions?: number | null;
}

/** Completions of one task by moderation status (`stats` of `GET api/CampaignEntry/list`, feature 011 R9). */
export interface EntryStats {
  approved: number;
  pending: number;
  rejected: number;
}

/** Entry action as edited by the panel (admin GraphQL `campaignById { campaignEntries }` / REST). */
export interface EntryMethod extends EntryMethodLevel3Fields {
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
  /**
   * Question (7), wallet network (22), event title (49), consent text (4) or order number label
   * (16; empty = no order number field)
   */
  entryLabel?: string | null;
  /**
   * Secret code (8). Private: only the organizer REST `api/CampaignEntry` returns it (never the
   * GraphQL schemas), so it is `null` when the entry was read through GraphQL.
   */
  entryValue?: string | null;
  /** Instruction (6), code hint (8), what to send (5), how to prove (16) or survey intro (46) */
  instructions?: string | null;
  /** Event start (49): UTC `timestamp without time zone` (no `Z`) */
  eventStartAt?: string | null;
  /** Event end (49): UTC `timestamp without time zone` (no `Z`) */
  eventEndAt?: string | null;
  /** Organizer REST list only (feature 011): completions approved / pending / rejected */
  stats?: EntryStats | null;
  /**
   * Feature 014: the task points to the brand profile of its network (or the brand website, type 1);
   * `targetUrl` then comes resolved. Always true for the Instagram 2/52 (forced by the API).
   */
  useBrandProfile?: boolean;
}

/** Fields of the answer (feature 008) and level 3 (feature 009) actions, sent with every insert/update. */
export interface EntryMethodAnswerFields extends EntryMethodLevel3Fields {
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
  /**
   * Feature 014: use the brand profile (or website, type 1); `targetUrl` is ignored by the API then.
   * Missing profile → 400 `BRAND_PROFILE_MISSING`; content link outside the brand → 400 `URL_NOT_FROM_BRAND`.
   */
  useBrandProfile?: boolean;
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
export interface EntryMethodData extends EntryMethodLevel3Fields {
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
  /**
   * Question (7), wallet network (22), event title (49), consent text (4) or order number label
   * (16). Never the secret code.
   */
  entryLabel?: string | null;
  /** Instruction (6), code hint (8), what to send (5), how to prove (16) or survey intro (46) */
  instructions?: string | null;
  /** Event start (49): UTC `timestamp without time zone` (no `Z`) */
  eventStartAt?: string | null;
  /** Event end (49): UTC `timestamp without time zone` (no `Z`) */
  eventEndAt?: string | null;
  /** Feature 014: `url` is the brand profile/website (already resolved by the API). */
  useBrandProfile?: boolean;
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
  | 'INVALID_WALLET'
  // Feature 009 (research R11): level 3 actions (complete-entry and submit-entry).
  | 'FILE_REQUIRED'
  | 'INVALID_FILE_TYPE'
  | 'FILE_TOO_LARGE'
  | 'SUBMISSION_PENDING'
  | 'REFERRAL_AUTOMATIC'
  | 'INVALID_SURVEY'
  | 'CONSENT_REQUIRED'
  | 'EMAIL_REQUIRED'
  | 'LOYALTY_NOT_ELIGIBLE'
  // Feature 010 (contracts/api.md §2–§3): e-mail confirmation (50, rule 4b) and e-mail invite (51).
  | 'EMAIL_NOT_CONFIRMED'
  | 'EMAIL_ALREADY_CONFIRMED'
  | 'INVALID_CONFIRMATION_LINK'
  | 'CONFIRMATION_LINK_EXPIRED'
  | 'CONFIRMATION_LINK_USED'
  | 'CONFIRMATION_RATE_LIMITED'
  | 'USE_INVITE_FORM'
  | 'NO_INVITE_SENT';

/** What the card needs to know after a completion request (success, refusal code or network failure). */
export interface EntryCompletionOutcome {
  ok: boolean;
  /** Refusal code (`sucesso: false`) */
  code?: EntryCompletionCode | string | null;
  /** `TOO_MANY_ATTEMPTS`: seconds until the next attempt is accepted */
  retryAfterSeconds?: number | null;
  /** The request failed (network, HTTP 5xx) */
  network?: boolean;
  /** HTTP 429: rate limit `entry` of complete-entry (30/min per IP) or `entry-upload` of submit-entry (5/min) */
  rateLimited?: boolean;
  /** `INVALID_SURVEY`: one message per question, prefixed by its id (`"q1: mensagem"`) */
  erros?: string[] | null;
}

/** What the "Confirmar e-mail" card/banner needs after `send-confirmation` (feature 010). */
export interface EmailSendOutcome {
  ok: boolean;
  /** `EMAIL_REQUIRED`, `EMAIL_ALREADY_CONFIRMED`, `CONFIRMATION_RATE_LIMITED`, `SEND_FAILED`… */
  code?: string | null;
  /** `CONFIRMATION_RATE_LIMITED` (or HTTP 429): seconds until a new link can be asked */
  retryAfterSeconds?: number | null;
  /** The request failed (network, HTTP 5xx) */
  network?: boolean;
  /** HTTP 429 of the policy `email` (per IP) */
  rateLimited?: boolean;
}

/** One e-mail of an `invite-friends` answer. */
export interface EmailInviteResultItem {
  email: string;
  /** `sent`, `INVALID_EMAIL`, `SELF`, `DUPLICATE`, `ALREADY_INVITED`, `ALREADY_REGISTERED`, `LIMIT_REACHED`, `SEND_FAILED` */
  status: string;
}

/** What the "Convidar amigos por e-mail" form needs after `invite-friends` (feature 010). */
export interface EmailInviteOutcome {
  /** `sucesso` of the answer (false also for `NO_INVITE_SENT`, which still has `results`) */
  ok: boolean;
  code?: string | null;
  /** One item per e-mail sent to the server (empty for a refusal of the completion rules) */
  results: EmailInviteResultItem[];
  /** Points earned by this send */
  entriesEarned: number;
  network?: boolean;
  rateLimited?: boolean;
  /** HTTP 400 (no e-mail or more than 5) */
  invalidRequest?: boolean;
}

/** Extra body of `complete-entry` for the level 3 actions (newsletter consent and survey answers). */
export interface EntryCompletionExtra {
  /** Newsletter (4): the participant checked the consent box */
  consent?: boolean;
  /** Survey (46): one answer per answered question (optional questions left empty are omitted) */
  surveyAnswers?: EntrySurveyAnswerInput[];
}

/** File sent by the upload (5) / manual purchase (16) cards (`submit-entry`, multipart). */
export interface EntrySubmissionInput {
  file: File;
  /** Purchase (16): order number typed by the participant (optional, up to 100) */
  orderNumber?: string | null;
}

/** Entry action being edited in the campaign builder (in memory, data-model §5). */
export interface EntryMethodFormItem extends EntryMethodLevel3Fields {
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
  /** Question (7), network (22), event title (49), consent text (4) or order number label (16); '' = empty */
  entryLabel?: string;
  /** Secret code (8), as typed; '' = empty */
  entryValue?: string;
  /** Instruction (6), code hint (8), what to send (5), how to prove (16) or survey intro (46); '' = empty */
  instructions?: string;
  /** Event start (49): `datetime-local` value (wall time in the campaign timezone); '' = empty */
  eventStartAt?: string;
  /** Event end (49): `datetime-local` value (wall time in the campaign timezone); '' = empty */
  eventEndAt?: string;
  /** Saved task only (feature 011): completions by status, from the organizer REST list */
  stats?: EntryStats | null;
  /**
   * Feature 014: "Perfil da marca" (true) × "Link de conteúdo" (false). Only meaningful for the
   * types with a brand target (`supportsBrandProfile`); missing = false (legacy tasks).
   */
  useBrandProfile?: boolean;
}
