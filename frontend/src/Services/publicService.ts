import { graphqlQuery, GRAPHQL_PUBLIC } from './graphqlClient';
import { getApiUrl, readApiError } from './apiHelpers';
import type { CampaignInfo } from '../types/campaign';
import type { EntryCompletionCode, EntryMethodData, EntrySurveyAnswerInput } from '../types/campaignEntry';
import type { PrizeInfo } from '../types/prize';
import type { SubmissionInfo } from '../types/submission';
import { parseSurveyData } from './entrySurvey';
import { CAMPAIGN_BRAND_FIELDS, toCampaignBrand } from './brandTarget';

const API_BASE = `${getApiUrl()}/api/Public`;

/** Page size limit configured on the GraphQL server (ModifyPagingOptions.MaxPageSize). */
const MAX_PAGE_SIZE = 50;

/**
 * Campaign fields fragment for public GraphQL queries.
 * `userId`, `password`, `geoCountries`, `welcomeEmailSubject` and `welcomeEmailBody` are ignored by
 * CampaignPublicType; the schema is single, so they do not exist on `Campaign` and must not be asked.
 */
const CAMPAIGN_FIELDS = `
  campaignId
  title
  description
  startTime
  endTime
  status
  nameRequired
  emailRequired
  phoneRequired
  minAge
  bgImage
  topImage
  youtubeUrl
  customCss
  minEntry
  slug
  timezone
  maxEntriesPerUser
  winnerCount
  isPublished
  themePrimaryColor
  themeSecondaryColor
  themeBgColor
  themeFont
  termsUrl
  redirectUrl
  welcomeEmailEnabled
  blockVpn
  requireEmailVerification
  entryType
  totalEntries
  totalParticipants
  viewCount
  gaTrackingId
  fbPixelId
  tiktokPixelId
  gtmId
  brandId
  language
  logoImageUrl
  topImageUrl
  bgImageUrl
  bgImageMode
  bgOverlay
  showViraltBadge
  brand {
    ${CAMPAIGN_BRAND_FIELDS}
  }
`;

/** Prize fields (PrizeType hides `couponCode`, so it is never asked). */
const PRIZE_FIELDS = `
  prizeId
  campaignId
  title
  description
  image
  imageUrl
  quantity
  prizeType
  sortOrder
  minEntriesRequired
`;

/**
 * CampaignEntry (entry action) fields. `entryValue` (the secret code of type 8) is private: the
 * schema ignores it and it is never asked (feature 008, research R5).
 */
const CAMPAIGN_ENTRY_FIELDS = `
  entryId
  campaignId
  entryType
  title
  entries
  daily
  mandatory
  unlockAfterPoints
  entryLabel
  sortOrder
  icon
  instructions
  targetUrl
  eventStartAt
  eventEndAt
  referralLimit
  minPreviousCampaigns
  surveyData
  minMentions
  useBrandProfile
`;

/** Leaderboard entry */
/** Winner shown on the public page of an ended campaign (public-safe fields only). */
export interface PublicWinner {
  winnerId: number;
  clientId: number;
  /** Participant display name (the same shown by the ranking) */
  name: string;
  prizeId: number | null;
  prizeTitle: string | null;
  /** UTC `timestamp without time zone` */
  selectedAt: string | null;
}

/** `winners(slug)` node as asked by `getWinners`. */
interface WinnerNode {
  winnerId: number;
  clientId: number;
  prizeId: number | null;
  selectedAt: string | null;
  client: { name: string | null } | null;
  prize: { title: string | null } | null;
}

export interface LeaderboardEntry {
  clientId: number;
  name: string;
  totalEntries: number;
  /** 1-based rank, derived from the order returned by the API. */
  position: number;
}

/**
 * Client entry: one completion of an entry action by the participant. A daily action may have
 * several rows (one per local day); see `Services/entryMethodState.ts`.
 */
export interface ClientEntry {
  clientEntryId: number;
  clientId: number;
  campaignId: number;
  /** `CampaignEntry.entryId` (null when the action was deleted: the completion is kept) */
  entryMethodId: number;
  value: string | null;
  points: number;
  /**
   * When the action was completed: UTC `timestamp without time zone`, serialized without `Z`
   * (parse with `parseUtcDate`).
   */
  completedAt: string | null;
  /** @deprecated same value as `completedAt` (kept for the current pages) */
  createdAt: string;
  /** `CLIENT_ENTRY_STATUS` (types/client.ts): 1 approved, 2 pending review, 3 rejected */
  status: number;
  /** Organizer's reason when `status` is rejected (optional, up to 300; feature 009) */
  rejectionReason?: string | null;
  /** When the organizer approved/rejected it (UTC, no `Z`) */
  reviewedAt?: string | null;
}

/**
 * Refusal codes of `complete-entry` (contracts/entry-methods-api.md §4), evaluated in this order;
 * feature 008 adds `WRONG_CODE`, `TOO_MANY_ATTEMPTS`, `INVALID_ANSWER` and `INVALID_WALLET`.
 */
export type CompleteEntryCode = EntryCompletionCode;

/** Public campaign with its prizes and entry actions, both sorted by `sortOrder`. */
export interface PublicCampaignDetails {
  campaign: CampaignInfo;
  prizes: PrizeInfo[];
  entryMethods: EntryMethodData[];
}

// ---------------------------------------------------------------------------------------------
// REST contract of backend/Viralt.API/Controllers/PublicController.cs (camelCase JSON)
// ---------------------------------------------------------------------------------------------

/** Language of the participant's e-mails (`clients.language`, feature 010): one of the app languages. */
export type ParticipantLanguage = 'pt' | 'en' | 'es';

/**
 * i18next language code (`pt-BR`, `en-US`, `es`…) → `ParticipantLanguage`. Anything else (or no
 * code) falls back to `pt`, the app default.
 */
export const toParticipantLanguage = (code: string | null | undefined): ParticipantLanguage => {
  const base = (code ?? '').trim().toLowerCase().split(/[-_]/)[0];
  return base === 'en' || base === 'es' ? base : 'pt';
};

/** POST /api/Public/register body (RegisterRequest) */
export interface RegisterData {
  campaignSlug: string;
  name: string;
  email: string;
  phone: string;
  /** ISO date (DateTime?) */
  birthday: string | null;
  /**
   * Referrer's public referral code, from `?ref=` (the backend resolves it with GetByReferralToken
   * in the same campaign; the secret token is not accepted)
   */
  referralToken: string | null;
  customFields?: Record<string, string> | null;
  /**
   * Active i18next language at sign-up (feature 010): the participant's e-mails go in it. The
   * PublicCampaignContext fills it from the active language; sent only when given.
   */
  language?: ParticipantLanguage;
}

/** POST /api/Public/register response: `{ sucesso, token, referralLink, totalEntries }` or `{ sucesso: false, mensagem }` */
export interface RegisterResult {
  sucesso: boolean;
  mensagem?: string | null;
  /**
   * Secret participant token: identifies the participant in complete-entry, submit and myEntries.
   * Kept only in localStorage; never goes in a link.
   */
  token?: string | null;
  /** The participant's public referral code (`clients.referral_token`): the value of `?ref=` */
  referralLink?: string | null;
  totalEntries?: number;
}

/** POST /api/Public/complete-entry body (CompleteEntryRequest) */
export interface CompleteEntryData {
  token: string;
  /** CampaignEntry.entryId */
  entryId: number;
  /**
   * Participant's answer: the question answer (7), the secret code (8) or the wallet address (22),
   * as typed (the server trims it). `null` for the other actions.
   */
  entryValue: string | null;
  /** Newsletter (4): consent box checked (feature 009) */
  consent?: boolean;
  /** Survey (46): answers, one per answered question (feature 009) */
  surveyAnswers?: EntrySurveyAnswerInput[];
}

/** POST /api/Public/submit-entry fields (multipart; feature 009, types 5 and 16). */
export interface SubmitEntryData {
  token: string;
  /** CampaignEntry.entryId */
  entryId: number;
  /** The file of the upload (5) / proof of purchase (16) */
  file: File;
  /** Purchase (16): optional order number (up to 100) */
  orderNumber?: string | null;
}

/**
 * POST /api/Public/submit-entry response: `{ sucesso, status: 2, entriesEarned: 0, totalEntries,
 * completedAt }`, or `{ sucesso: false, mensagem, code }` (`FILE_REQUIRED`, `INVALID_FILE_TYPE`,
 * `FILE_TOO_LARGE`, `SUBMISSION_PENDING` and the rules of complete-entry).
 */
export interface SubmitEntryResult {
  sucesso: boolean;
  mensagem?: string | null;
  code?: CompleteEntryCode | string | null;
  /** `CLIENT_ENTRY_STATUS`: 2 (pending review) on success */
  status?: number;
  entriesEarned?: number;
  totalEntries?: number;
  completedAt?: string | null;
  pointsMissing?: number | null;
}

/**
 * POST /api/Public/complete-entry response: `{ sucesso, entriesEarned, totalEntries, completedAt }`
 * or, on refusal (still HTTP 200), `{ sucesso: false, mensagem, code, pointsMissing? }`.
 */
export interface CompleteEntryResult {
  sucesso: boolean;
  mensagem?: string | null;
  /** Refusal code, used for the localized message (`entryMethod.errors.<code>`). Unknown codes may come from newer APIs. */
  code?: CompleteEntryCode | string | null;
  entriesEarned?: number;
  /** Participant's new total (includes referral bonuses) */
  totalEntries?: number;
  /** UTC timestamp of the completion, without `Z` (success only) */
  completedAt?: string | null;
  /** Points still missing to unlock the action (`code: 'locked'` only) */
  pointsMissing?: number | null;
  /** Seconds until a new secret-code attempt is accepted (`code: 'TOO_MANY_ATTEMPTS'` only) */
  retryAfterSeconds?: number | null;
  /** `CLIENT_ENTRY_STATUS` of the row created (1 for every non-moderated action) */
  status?: number;
  /** `INVALID_SURVEY`: one message per question, `"{questionId}: mensagem"` */
  erros?: string[] | null;
}

// --- Feature 010: e-mail confirmation (50) and e-mail invite (51), contracts/api.md §2–§3 ---

/**
 * POST /api/Public/send-confirmation response (HTTP 200): `{ sucesso }` or `{ sucesso: false, code,
 * mensagem, retryAfterSeconds? }` (`EMAIL_REQUIRED`, `EMAIL_ALREADY_CONFIRMED`,
 * `CONFIRMATION_RATE_LIMITED`, `SEND_FAILED`, `client_not_found`). The policy `email` (10/min per
 * IP) throws an `ApiError` 429.
 */
export interface SendConfirmationResult {
  sucesso: boolean;
  mensagem?: string | null;
  code?: string | null;
  /** `CONFIRMATION_RATE_LIMITED`: seconds until a new link can be asked */
  retryAfterSeconds?: number | null;
}

/**
 * POST /api/Public/confirm-email response (always HTTP 200): success with the points credited by the
 * confirm-e-mail task (0 when the campaign has none or it is closed), or `code`
 * (`INVALID_CONFIRMATION_LINK`, `CONFIRMATION_LINK_EXPIRED`, `CONFIRMATION_LINK_USED`). The slug comes
 * also on expired/used links, so the page can offer a new one.
 */
export interface ConfirmParticipantEmailResult {
  sucesso: boolean;
  mensagem?: string | null;
  code?: string | null;
  campaignSlug?: string | null;
  entriesEarned?: number | null;
  totalEntries?: number | null;
}

/** Status of one e-mail of `invite-friends` (contracts/api.md §3, in the order the server checks). */
export type InviteEmailStatus =
  | 'sent'
  | 'INVALID_EMAIL'
  | 'SELF'
  | 'DUPLICATE'
  | 'ALREADY_INVITED'
  | 'ALREADY_REGISTERED'
  | 'LIMIT_REACHED'
  | 'SEND_FAILED';

export interface InviteEmailResult {
  email: string;
  status: InviteEmailStatus | string;
}

/** POST /api/Public/invite-friends body: 1 to 5 e-mails (outside that, HTTP 400). */
export interface InviteFriendsData {
  token: string;
  /** `CampaignEntry.entryId` of the e-mail invite task (51) */
  entryId: number;
  emails: string[];
}

/**
 * POST /api/Public/invite-friends response: the `complete-entry` shape (refusals of the completion
 * rules keep their `code`) plus one result per e-mail; `NO_INVITE_SENT` when none went out.
 */
export interface InviteFriendsResult extends CompleteEntryResult {
  results?: InviteEmailResult[] | null;
}

/** `myParticipant(token)` (public GraphQL): state of the participant of the secret token. */
export interface MyParticipantInfo {
  emailVerified: boolean;
}

/** `myInvites(token)`: one invite sent by the participant, most recent first, e-mail masked. */
export interface MyInviteInfo {
  /** e.g. `an***@gmail.com` (never the full address) */
  maskedEmail: string;
  /** UTC `timestamp without time zone` (no `Z`) */
  createdAt: string | null;
  /** The friend signed up in the campaign */
  registered: boolean;
}

/** POST /api/Public/track-view body (TrackViewRequest) */
export interface TrackViewData {
  campaignSlug: string;
  referrer: string | null;
}

/** POST /api/Public/submit body (SubmitRequest); the file must already be uploaded (`fileUrl`) */
export interface SubmitData {
  token: string;
  fileUrl: string;
  /** 0 = image, 1 = video */
  fileType: number;
  caption: string | null;
}

/** POST /api/Public/submit response: `{ sucesso, submission }` or `{ sucesso: false, mensagem }` */
export interface SubmitResult {
  sucesso: boolean;
  mensagem?: string | null;
  submission?: SubmissionInfo | null;
}

/** POST /api/Public/vote/{id} response: `{ sucesso, voteCount }` or `{ sucesso: false, mensagem }` */
export interface VoteResult {
  sucesso: boolean;
  mensagem?: string | null;
  voteCount?: number;
}

/** Status-only result (StatusResult DTO: track-view) */
export interface PublicStatusResult {
  sucesso: boolean;
  mensagem: string | null;
  erros?: string[] | null;
}

// ---------------------------------------------------------------------------------------------
// Raw GraphQL shapes (HotChocolate camelCase of backend/Viralt.Domain/Models)
// ---------------------------------------------------------------------------------------------

/** `Prize` as returned by the public schema (no `couponCode`). */
interface PrizeNode extends Omit<PrizeInfo, 'couponCode'> {}

/** `CampaignEntry` as returned by the public schema. */
interface CampaignEntryNode {
  entryId: number;
  campaignId: number;
  entryType: number;
  title: string | null;
  entries: number;
  daily: boolean;
  mandatory: boolean;
  /** 0 = available from the start */
  unlockAfterPoints: number | null;
  entryLabel: string | null;
  sortOrder: number;
  icon: string | null;
  instructions: string | null;
  targetUrl: string | null;
  eventStartAt?: string | null;
  eventEndAt?: string | null;
  referralLimit?: number | null;
  minPreviousCampaigns?: number | null;
  /** JSON string `{ questions: [...] }` (survey 46) */
  surveyData?: string | null;
  /** Feature 011: tag friends (55) minimum */
  minMentions?: number | null;
  /** Feature 014: `targetUrl` is the brand profile/website (already resolved) */
  useBrandProfile?: boolean | null;
}

/** Fields of CampaignInfo that the public schema hides. */
type HiddenCampaignField = 'userId' | 'password' | 'geoCountries' | 'welcomeEmailSubject' | 'welcomeEmailBody';

/** `Campaign` as returned by `campaign(slug)` (with navigations). */
interface CampaignNode extends Omit<CampaignInfo, HiddenCampaignField> {
  prizes?: PrizeNode[] | null;
  campaignEntries?: CampaignEntryNode[] | null;
}

/** `Client` row of the paged `leaderboard` (ClientPublicType). */
interface LeaderboardNode {
  clientId: number;
  name: string | null;
  totalEntries: number;
}

/** `ClientEntry` as returned by `myEntries`. */
interface ClientEntryNode {
  clientEntryId: number;
  clientId: number;
  entryId: number;
  status: number;
  entryValue: string | null;
  completedAt: string | null;
  entriesEarned: number;
  rejectionReason?: string | null;
  reviewedAt?: string | null;
  entry?: { campaignId: number } | null;
}

const bySortOrder = <T extends { sortOrder: number }>(a: T, b: T): number => (a.sortOrder ?? 0) - (b.sortOrder ?? 0);

const toPrizeInfo = (node: PrizeNode): PrizeInfo => ({ ...node, couponCode: null });

const toEntryMethod = (node: CampaignEntryNode): EntryMethodData => ({
  entryMethodId: node.entryId,
  title: node.title || node.entryLabel || '',
  description: node.instructions || node.entryLabel || null,
  points: node.entries ?? 0,
  entryType: node.entryType,
  icon: node.icon ?? null,
  url: node.targetUrl ?? null,
  daily: node.daily ?? false,
  mandatory: node.mandatory ?? false,
  unlockAfterPoints: node.unlockAfterPoints ?? 0,
  sortOrder: node.sortOrder ?? 0,
  entryLabel: node.entryLabel ?? null,
  instructions: node.instructions ?? null,
  eventStartAt: node.eventStartAt ?? null,
  eventEndAt: node.eventEndAt ?? null,
  referralLimit: node.referralLimit ?? null,
  minPreviousCampaigns: node.minPreviousCampaigns ?? null,
  survey: parseSurveyData(node.surveyData),
  minMentions: node.minMentions ?? null,
  // Feature 014: absent on older payloads (undefined keeps the shape of the other entries).
  useBrandProfile: node.useBrandProfile ?? undefined,
});

const toCampaignInfo = (node: CampaignNode): CampaignInfo => {
  const fields: CampaignNode = { ...node };
  delete fields.prizes;
  delete fields.campaignEntries;
  const campaign: CampaignInfo = {
    ...fields,
    // Hidden from the public schema: not available to anonymous visitors.
    userId: null,
    password: null,
    geoCountries: null,
    welcomeEmailSubject: null,
    welcomeEmailBody: null,
  };
  // Feature 014: the brand ("por {marca}", "Quem promove"), only when the query brought it.
  if ('brand' in node) campaign.brand = toCampaignBrand(node.brand, node.brandId ?? null);
  return campaign;
};

/** Current UTC instant in the API format (`timestamp without time zone`: no `Z`). */
const utcNowWithoutZone = (): string => new Date().toISOString().replace(/Z$/, '');

/**
 * Local ClientEntry for an entry action just completed: complete-entry returns no ClientEntry
 * (only `entriesEarned`/`totalEntries`/`completedAt`), so the row is built here until myEntries is
 * reloaded. `completedAt` is the one returned by the API, or "now" (UTC) when absent.
 */
export const toLocalClientEntry = (
  entryId: number,
  entriesEarned: number,
  completedAt: string | null = null,
  value: string | null = null,
  status: number = 1,
): ClientEntry => {
  const at = completedAt || utcNowWithoutZone();
  return {
    clientEntryId: 0,
    clientId: 0,
    campaignId: 0,
    entryMethodId: entryId,
    // The answer just accepted (the server keeps it trimmed), for the "Sua resposta" recap.
    value: value === null ? null : value.trim(),
    points: entriesEarned,
    completedAt: at,
    createdAt: at,
    // 2 = "em análise" for a file just sent (upload/purchase); 1 for every other completion.
    status,
  };
};

/** Public Service — Unauthenticated API operations for campaign participants */
class PublicService {

  /** Non-2xx responses throw an `ApiError` with the HTTP status (e.g. 429 of the rate limit `entry`). */
  private async handleResponse<T>(response: Response): Promise<T> {
    if (!response.ok) {
      throw await readApiError(response);
    }
    return response.json();
  }

  /**
   * Get a published campaign by slug, with its prizes and entry actions (GraphQL, no auth).
   * `campaign(slug)` is a list (IQueryable + UseProjection): the first item is used.
   */
  async getCampaignDetails(slug: string): Promise<PublicCampaignDetails | null> {
    const query = `
      query GetPublicCampaign($slug: String!) {
        campaign(slug: $slug) {
          ${CAMPAIGN_FIELDS}
          prizes {
            ${PRIZE_FIELDS}
          }
          campaignEntries {
            ${CAMPAIGN_ENTRY_FIELDS}
          }
        }
      }
    `;
    const data = await graphqlQuery<{ campaign: CampaignNode[] | null }>(
      GRAPHQL_PUBLIC, query, { slug }, false
    );
    const node = data?.campaign?.[0];
    if (!node) return null;

    return {
      campaign: toCampaignInfo(node),
      prizes: [...(node.prizes ?? [])].sort(bySortOrder).map(toPrizeInfo),
      entryMethods: [...(node.campaignEntries ?? [])].sort(bySortOrder).map(toEntryMethod),
    };
  }

  /** Get public campaign by slug (GraphQL, no auth). Returns the first match or null. */
  async getCampaign(slug: string): Promise<CampaignInfo | null> {
    const details = await this.getCampaignDetails(slug);
    return details ? details.campaign : null;
  }

  /**
   * Get leaderboard for a campaign (GraphQL, no auth).
   * `leaderboard` uses offset paging (`skip`/`take`, `{ items, totalCount }`) and is already ordered by
   * total entries; the position is derived from the index.
   */
  async getLeaderboard(slug: string, top: number = 10): Promise<LeaderboardEntry[]> {
    const take = Math.min(Math.max(Math.trunc(top) || 1, 1), MAX_PAGE_SIZE);
    const query = `
      query GetLeaderboard($slug: String!, $skip: Int!, $take: Int!) {
        leaderboard(slug: $slug, skip: $skip, take: $take) {
          items {
            clientId
            name
            totalEntries
          }
          totalCount
        }
      }
    `;
    const data = await graphqlQuery<{ leaderboard: { items: LeaderboardNode[] | null; totalCount: number } | null }>(
      GRAPHQL_PUBLIC, query, { slug, skip: 0, take }, false
    );
    return (data?.leaderboard?.items ?? []).map((item, index) => ({
      clientId: item.clientId,
      name: item.name ?? '',
      totalEntries: item.totalEntries,
      position: index + 1,
    }));
  }

  /**
   * Winners of an ended campaign (GraphQL `winners(slug)`, no auth), most recent draw first. Only
   * public-safe fields: the participant's display name and the prize title — never e-mail, phone,
   * claim data or tokens.
   */
  async getWinners(slug: string): Promise<PublicWinner[]> {
    const query = `
      query GetWinners($slug: String!) {
        winners(slug: $slug) {
          winnerId
          clientId
          prizeId
          selectedAt
          client {
            name
          }
          prize {
            title
          }
        }
      }
    `;
    const data = await graphqlQuery<{ winners: WinnerNode[] | null }>(GRAPHQL_PUBLIC, query, { slug }, false);
    return (data?.winners ?? []).map((node): PublicWinner => ({
      winnerId: node.winnerId,
      clientId: node.clientId,
      name: node.client?.name ?? '',
      prizeId: node.prizeId ?? null,
      prizeTitle: node.prize?.title ?? null,
      selectedAt: node.selectedAt ?? null,
    }));
  }

  /**
   * Get every completion of a participant by token (GraphQL, no auth). Rows are not merged: a daily
   * action has one row per completion, each with its own `completedAt` (UTC without `Z`).
   */
  async getMyEntries(token: string): Promise<ClientEntry[]> {
    const query = `
      query GetMyEntries($token: String!) {
        myEntries(token: $token) {
          clientEntryId
          clientId
          entryId
          status
          entryValue
          completedAt
          entriesEarned
          rejectionReason
          reviewedAt
          entry {
            campaignId
          }
        }
      }
    `;
    const data = await graphqlQuery<{ myEntries: ClientEntryNode[] | null }>(
      GRAPHQL_PUBLIC, query, { token }, false
    );
    return (data?.myEntries ?? []).map((node) => ({
      clientEntryId: node.clientEntryId,
      clientId: node.clientId,
      campaignId: node.entry?.campaignId ?? null,
      entryMethodId: node.entryId,
      value: node.entryValue ?? null,
      points: node.entriesEarned ?? 0,
      completedAt: node.completedAt ?? null,
      createdAt: node.completedAt ?? null,
      status: node.status,
      rejectionReason: node.rejectionReason ?? null,
      reviewedAt: node.reviewedAt ?? null,
    }));
  }

  private async post<T>(path: string, body?: unknown): Promise<T> {
    const response = await fetch(`${API_BASE}${path}`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: body === undefined ? undefined : JSON.stringify(body),
    });
    return this.handleResponse<T>(response);
  }

  /** Register a new participant (REST, no auth). The campaign must be active (status 2). */
  async register(data: RegisterData): Promise<RegisterResult> {
    const body: RegisterData = {
      campaignSlug: data.campaignSlug,
      name: data.name,
      email: data.email,
      phone: data.phone,
      birthday: data.birthday,
      referralToken: data.referralToken,
    };
    if (data.customFields) body.customFields = data.customFields;
    if (data.language) body.language = toParticipantLanguage(data.language);
    return this.post<RegisterResult>('/register', body);
  }

  /**
   * Complete an entry action (REST, no auth). Refusals come as HTTP 200 `sucesso: false`; the rate
   * limit `entry` (30/min per IP) throws an `ApiError` with status 429; a network failure throws a TypeError.
   */
  async completeEntry(data: CompleteEntryData): Promise<CompleteEntryResult> {
    const body: CompleteEntryData = { token: data.token, entryId: data.entryId, entryValue: data.entryValue };
    // Level 3 fields only when given (the other actions keep the feature 008 body).
    if (data.consent !== undefined) body.consent = data.consent;
    if (data.surveyAnswers !== undefined) {
      body.surveyAnswers = data.surveyAnswers.map((answer) => {
        const item: EntrySurveyAnswerInput = { questionId: answer.questionId };
        if (answer.text !== undefined && answer.text !== null) item.text = answer.text;
        if (answer.optionIds !== undefined && answer.optionIds !== null) item.optionIds = [...answer.optionIds];
        return item;
      });
    }
    return this.post<CompleteEntryResult>('/complete-entry', body);
  }

  /**
   * Send the file of an upload (5) or manual purchase (16) task (REST multipart, no auth). The row
   * is created "em análise" (status 2, 0 points); refusals come as HTTP 200 `sucesso: false` with a
   * `code`; the rate limit `entry-upload` (5/min per IP) throws an `ApiError` with status 429.
   */
  async submitEntry(data: SubmitEntryData): Promise<SubmitEntryResult> {
    const form = new FormData();
    form.append('token', data.token);
    form.append('entryId', String(data.entryId));
    form.append('file', data.file, data.file.name);
    const orderNumber = (data.orderNumber ?? '').trim();
    if (orderNumber) form.append('orderNumber', orderNumber);
    // No Content-Type: the browser sets the multipart boundary.
    const response = await fetch(`${API_BASE}/submit-entry`, { method: 'POST', body: form });
    return this.handleResponse<SubmitEntryResult>(response);
  }

  /**
   * Feature 010: participant state of the secret token (`myParticipant`, GraphQL, no auth); null
   * when the token is unknown.
   */
  async getMyParticipant(token: string): Promise<MyParticipantInfo | null> {
    const query = `
      query GetMyParticipant($token: String!) {
        myParticipant(token: $token) {
          emailVerified
        }
      }
    `;
    const data = await graphqlQuery<{ myParticipant: MyParticipantInfo | null }>(
      GRAPHQL_PUBLIC, query, { token }, false
    );
    const node = data?.myParticipant;
    return node ? { emailVerified: !!node.emailVerified } : null;
  }

  /** Feature 010: invites by e-mail sent by the participant (`myInvites`, most recent first, masked). */
  async getMyInvites(token: string): Promise<MyInviteInfo[]> {
    const query = `
      query GetMyInvites($token: String!) {
        myInvites(token: $token) {
          maskedEmail
          createdAt
          registered
        }
      }
    `;
    const data = await graphqlQuery<{ myInvites: MyInviteInfo[] | null }>(
      GRAPHQL_PUBLIC, query, { token }, false
    );
    return (data?.myInvites ?? []).map((node) => ({
      maskedEmail: node.maskedEmail ?? '',
      createdAt: node.createdAt ?? null,
      registered: !!node.registered,
    }));
  }

  /**
   * Feature 010: sends (or re-sends) the confirmation link to the participant's e-mail (REST, no
   * auth). Refusals come as HTTP 200 with a `code`; the policy `email` throws an ApiError 429.
   */
  async sendConfirmation(token: string): Promise<SendConfirmationResult> {
    return this.post<SendConfirmationResult>('/send-confirmation', { token });
  }

  /** Feature 010: confirms the participant's e-mail with the code of the link (`?code=`). */
  async confirmParticipantEmail(code: string): Promise<ConfirmParticipantEmailResult> {
    return this.post<ConfirmParticipantEmailResult>('/confirm-email', { code });
  }

  /**
   * Feature 010: invites 1 to 5 friends by e-mail for the task 51 (REST, no auth). The result has one
   * status per e-mail; 400 (count outside 1–5) and 429 throw an ApiError.
   */
  async inviteFriends(data: InviteFriendsData): Promise<InviteFriendsResult> {
    const body: InviteFriendsData = { token: data.token, entryId: data.entryId, emails: [...data.emails] };
    return this.post<InviteFriendsResult>('/invite-friends', body);
  }

  /** Track a campaign page view (REST, no auth) */
  async trackView(data: TrackViewData): Promise<PublicStatusResult> {
    const body: TrackViewData = { campaignSlug: data.campaignSlug, referrer: data.referrer };
    return this.post<PublicStatusResult>('/track-view', body);
  }

  /** Send a contest submission for an already uploaded file (REST, no auth) */
  async submit(data: SubmitData): Promise<SubmitResult> {
    const body: SubmitData = { token: data.token, fileUrl: data.fileUrl, fileType: data.fileType, caption: data.caption };
    return this.post<SubmitResult>('/submit', body);
  }

  /** Vote for a submission (REST, no auth; one vote per IP) */
  async vote(submissionId: number): Promise<VoteResult> {
    return this.post<VoteResult>(`/vote/${submissionId}`);
  }
}

export const publicService = new PublicService();
export default PublicService;
