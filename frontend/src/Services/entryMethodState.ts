import { parseUtcDate } from './apiHelpers';
import {
  ENTRY_ACTION_TYPE, getEntryActionKind, isEntryActionAvailable,
} from './entryActionCatalog';
import type { EntryCompletionOutcome } from '../types/campaignEntry';

/**
 * Participant-side state of an entry action (data-model §6). The server applies the same rules
 * (research R5–R7); this only mirrors them for the UI.
 */
export type EntryMethodStateName =
  | 'closed'
  | 'waitingMandatory'
  | 'locked'
  | 'doneToday'
  | 'done'
  | 'available'
  // Feature 009 (components.md §31.7): moderated tasks and the referral limit.
  | 'pending'
  | 'rejected'
  | 'referralCapped'
  // Feature 010 (components.md §34.4): campaign that requires a confirmed e-mail, and the e-mail
  // invite (51) limit.
  | 'waitingEmail'
  | 'inviteCapped';

/** Default "Convites que pontuam" of the e-mail invite (51) when `referralLimit` is empty. */
export const DEFAULT_EMAIL_INVITE_LIMIT = 20;

/** Invites that still earn points: the task limit (`referralLimit`, empty = 20) minus the ones sent. */
export const emailInviteLimit = (referralLimit: number | null | undefined): number =>
  typeof referralLimit === 'number' && Number.isFinite(referralLimit) && referralLimit > 0
    ? Math.trunc(referralLimit)
    : DEFAULT_EMAIL_INVITE_LIMIT;

/** `client_entries.status` (mirror of `CLIENT_ENTRY_STATUS` in types/client.ts). */
const STATUS_APPROVED = 1;
const STATUS_PENDING = 2;
const STATUS_REJECTED = 3;

/** Fallback when the campaign timezone is empty or not a valid IANA id (research R6). */
export const DEFAULT_CAMPAIGN_TIMEZONE = 'America/Sao_Paulo';

/** Rule fields of an entry action (`EntryMethodData` of the public page satisfies it). */
export interface EntryMethodRuleInput {
  entryMethodId: number;
  daily: boolean;
  mandatory: boolean;
  /** 0 = available from the start */
  unlockAfterPoints: number;
  /** `EntryActionType`; the referral (3) is never "done", it counts referrals (feature 009) */
  entryType?: number;
  /** Referral (3): max referrals that earn points; `null` = no limit */
  referralLimit?: number | null;
}

/** One completion row (`ClientEntry` of `publicService.getMyEntries` satisfies it). */
export interface EntryCompletionInput {
  /** `CampaignEntry.entryId` (null when the action was deleted) */
  entryMethodId: number | null;
  /** UTC `timestamp without time zone` (no `Z`) — or any ISO string with a zone designator */
  completedAt: string | null;
  /** 1 approved (default for older rows), 2 pending review, 3 rejected (feature 009, R2) */
  status?: number | null;
  /** Organizer reason of a rejected row */
  rejectionReason?: string | null;
}

/** Approved row (rows without status are approved, as before feature 009). */
export const isApprovedCompletion = (completion: EntryCompletionInput): boolean =>
  completion.status === undefined || completion.status === null || completion.status === STATUS_APPROVED;

export const isPendingCompletion = (completion: EntryCompletionInput): boolean => completion.status === STATUS_PENDING;

export const isRejectedCompletion = (completion: EntryCompletionInput): boolean => completion.status === STATUS_REJECTED;

/** Rows that count for the rules (R2): approved and pending; rejected rows count for nothing. */
const countsForRules = (completion: EntryCompletionInput): boolean => !isRejectedCompletion(completion);

export interface EntryMethodStateInput {
  entry: EntryMethodRuleInput;
  /** Completions of the participant (all actions or only this one: filtered by `entryMethodId`). */
  completions: readonly EntryCompletionInput[];
  /** Participant's current total of points (`Client.totalEntries`). */
  totalPoints: number;
  /** True when some mandatory action is not completed yet (see `hasPendingMandatory`). */
  hasPendingMandatory: boolean;
  /** False when the campaign is out of its period or finished. */
  campaignOpen: boolean;
  /** Campaign IANA timezone (`Campaign.timezone`); empty/invalid → America/Sao_Paulo. */
  timezone: string | null | undefined;
  /** Current instant (injected for testability). */
  now: Date | number;
  /**
   * Feature 010 (rule 4b): the campaign requires a confirmed e-mail and the registered participant
   * has not confirmed it. Every task but "Confirmar e-mail" (50) waits (`waitingEmail`).
   */
  emailNotConfirmed?: boolean;
}

export interface EntryMethodStateResult {
  state: EntryMethodStateName;
  /** Points still missing to unlock (> 0 only when `state === 'locked'`). */
  pointsMissing: number;
}

const formatterCache = new Map<string, Intl.DateTimeFormat>();

const createFormatter = (timeZone: string): Intl.DateTimeFormat =>
  new Intl.DateTimeFormat('en-CA', { timeZone, year: 'numeric', month: '2-digit', day: '2-digit' });

/** `en-CA` calendar-date formatter for the timezone, falling back to America/Sao_Paulo. */
const getDateFormatter = (timezone: string | null | undefined): Intl.DateTimeFormat => {
  const requested = (timezone ?? '').trim() || DEFAULT_CAMPAIGN_TIMEZONE;
  const cached = formatterCache.get(requested);
  if (cached) return cached;
  let formatter: Intl.DateTimeFormat;
  try {
    formatter = createFormatter(requested);
  } catch {
    // RangeError: not a valid IANA id.
    formatter = formatterCache.get(DEFAULT_CAMPAIGN_TIMEZONE) ?? createFormatter(DEFAULT_CAMPAIGN_TIMEZONE);
    formatterCache.set(DEFAULT_CAMPAIGN_TIMEZONE, formatter);
  }
  formatterCache.set(requested, formatter);
  return formatter;
};

/** Resolves the timezone actually used: the campaign one when valid, otherwise America/Sao_Paulo. */
export const resolveCampaignTimezone = (timezone: string | null | undefined): string =>
  getDateFormatter(timezone).resolvedOptions().timeZone;

/**
 * Local calendar date (`YYYY-MM-DD`) of an instant in the campaign timezone.
 * Returns null for an invalid instant.
 */
export const toCampaignLocalDate = (instant: Date | number, timezone: string | null | undefined): string | null => {
  const time = typeof instant === 'number' ? instant : instant.getTime();
  if (!Number.isFinite(time)) return null;
  const parts = getDateFormatter(timezone).formatToParts(new Date(time));
  const part = (type: Intl.DateTimeFormatPartTypes): string => parts.find((p) => p.type === type)?.value ?? '';
  return `${part('year')}-${part('month')}-${part('day')}`;
};

const isCompletionOf = (completion: EntryCompletionInput, entryMethodId: number): boolean =>
  completion.entryMethodId === entryMethodId;

/** Entry fields read by `hasPendingMandatory`; `entryType` (when given) filters out disabled types. */
export type MandatoryRuleInput = Pick<EntryMethodRuleInput, 'entryMethodId' | 'mandatory'> & { entryType?: number };

/** Options of `hasPendingMandatory`. */
export interface PendingMandatoryOptions {
  /**
   * Feature 010: false when the participant registered without e-mail. A mandatory "Confirmar
   * e-mail" (50) can never be done by them, so it does not block the others (server rule).
   */
  participantHasEmail?: boolean;
}

/**
 * True when some mandatory action has no completion yet (research R7: while this holds, only the
 * mandatory actions are available). A mandatory action of a type not enabled in this release
 * (e.g. legacy Instagram rows) never blocks the others, as on the server; neither does a mandatory
 * "Confirmar e-mail" for a participant without e-mail (feature 010).
 */
export const hasPendingMandatory = (
  entries: readonly MandatoryRuleInput[],
  completions: readonly EntryCompletionInput[],
  options: PendingMandatoryOptions = {},
): boolean =>
  entries.some((entry) =>
    entry.mandatory
    && (entry.entryType === undefined || isEntryActionAvailable(entry.entryType))
    && !(options.participantHasEmail === false && entry.entryType !== undefined
      && getEntryActionKind(entry.entryType) === 'confirmEmail')
    // A submission "em análise" already counts (R2); a rejected one does not.
    && !completions.some((c) => isCompletionOf(c, entry.entryMethodId) && countsForRules(c)));

/** Campaign statuses that close participation (3 Ended, 4 Paused, 5 Archived; mirror of the server). */
export const CLOSED_CAMPAIGN_STATUSES: ReadonlySet<number> = new Set([3, 4, 5]);

/** Campaign fields read by `isCampaignOpen` (`CampaignInfo` satisfies it). */
export interface CampaignOpenInput {
  isPublished: boolean;
  status: number;
  /** UTC `timestamp without time zone` (no `Z`) */
  startTime: string | null;
  endTime: string | null;
}

/**
 * Whether participants can complete actions now (server rule `campaign_closed`): published, status
 * not Ended/Paused/Archived, and `now` inside `startTime`/`endTime` (both UTC).
 */
export const isCampaignOpen = (campaign: CampaignOpenInput, now: Date | number): boolean => {
  if (!campaign.isPublished || CLOSED_CAMPAIGN_STATUSES.has(campaign.status)) return false;
  const time = typeof now === 'number' ? now : now.getTime();
  const start = parseUtcDate(campaign.startTime);
  const end = parseUtcDate(campaign.endTime);
  if (!Number.isNaN(start) && time < start) return false;
  if (!Number.isNaN(end) && time > end) return false;
  return true;
};

/** Campaign statuses of a finished campaign (3 Ended, 5 Archived): its winners may be drawn. */
export const ENDED_CAMPAIGN_STATUSES: ReadonlySet<number> = new Set([3, 5]);

/**
 * Whether the campaign has ended (feature 012: the page shows the winners instead of the ranking):
 * status Ended/Archived, or `endTime` already in the past. A paused campaign has not ended.
 */
export const isCampaignEnded = (campaign: CampaignOpenInput, now: Date | number): boolean => {
  if (ENDED_CAMPAIGN_STATUSES.has(campaign.status)) return true;
  if (campaign.status === 4) return false;
  const time = typeof now === 'number' ? now : now.getTime();
  const end = parseUtcDate(campaign.endTime);
  return !Number.isNaN(end) && time > end;
};

/**
 * State of an entry action for the participant. Rules are evaluated in the order of data-model §6;
 * the first that applies wins: closed → waitingEmail → waitingMandatory → locked → doneToday → done
 * → available. "Today" is the calendar day in the campaign timezone; `completedAt` without zone is
 * read as UTC.
 */
export const getEntryMethodState = ({
  entry, completions, totalPoints, hasPendingMandatory: pendingMandatory, campaignOpen, timezone, now,
  emailNotConfirmed = false,
}: EntryMethodStateInput): EntryMethodStateResult => {
  const own = completions.filter((c) => isCompletionOf(c, entry.entryMethodId));
  const kind = entry.entryType !== undefined ? getEntryActionKind(entry.entryType) : null;
  const isReferral = kind === 'referral';
  const isEmailInvite = kind === 'emailInvite';

  const today = entry.daily ? toCampaignLocalDate(now, timezone) : null;
  const isToday = (c: EntryCompletionInput): boolean => {
    if (today === null) return false;
    const completedAt = parseUtcDate(c.completedAt);
    return !Number.isNaN(completedAt) && toCampaignLocalDate(completedAt, timezone) === today;
  };
  /** Rows that decide done/pending/rejected: every row, or only today's for a daily task. */
  const relevant = entry.daily ? own.filter(isToday) : own;

  // "Em análise" wins over "Campanha encerrada": the decision still comes (§31.7).
  if (!isReferral && !isEmailInvite && !relevant.some(isApprovedCompletion) && relevant.some(isPendingCompletion)) {
    return { state: 'pending', pointsMissing: 0 };
  }

  if (!campaignOpen) return { state: 'closed', pointsMissing: 0 };

  // Rule 4b (feature 010): only the "Confirmar e-mail" task stays open until the e-mail is confirmed.
  if (emailNotConfirmed && kind !== 'confirmEmail') return { state: 'waitingEmail', pointsMissing: 0 };

  if (!entry.mandatory && pendingMandatory) return { state: 'waitingMandatory', pointsMissing: 0 };

  const threshold = Math.max(0, entry.unlockAfterPoints || 0);
  const points = Number.isFinite(totalPoints) ? totalPoints : 0;
  if (points < threshold) return { state: 'locked', pointsMissing: threshold - points };

  if (isEmailInvite) {
    // One approved row per invite sent; the task is never "done", it is capped by the limit.
    const count = own.filter(isApprovedCompletion).length;
    return { state: count >= emailInviteLimit(entry.referralLimit) ? 'inviteCapped' : 'available', pointsMissing: 0 };
  }

  if (isReferral) {
    // One approved row per friend who signed up; the task itself is never "done".
    const limit = entry.referralLimit ?? null;
    const count = own.filter(isApprovedCompletion).length;
    return { state: limit !== null && limit > 0 && count >= limit ? 'referralCapped' : 'available', pointsMissing: 0 };
  }

  if (relevant.some(isApprovedCompletion)) {
    return { state: entry.daily ? 'doneToday' : 'done', pointsMissing: 0 };
  }
  if (relevant.some(isRejectedCompletion)) return { state: 'rejected', pointsMissing: 0 };
  return { state: 'available', pointsMissing: 0 };
};

/** Referrals that earned points (one approved row of the referral task per friend). */
export const countReferrals = (entryMethodId: number, completions: readonly EntryCompletionInput[]): number =>
  completions.filter((c) => isCompletionOf(c, entryMethodId) && isApprovedCompletion(c)).length;

/** Latest row of a task (by `completedAt`, list order for ties), or null. */
export const latestCompletionOf = <T extends EntryCompletionInput>(
  entryMethodId: number,
  completions: readonly T[],
): T | null => {
  let latest: { row: T; at: number } | null = null;
  completions.forEach((completion, index) => {
    if (!isCompletionOf(completion, entryMethodId)) return;
    const parsed = parseUtcDate(completion.completedAt);
    const at = Number.isNaN(parsed) ? index : parsed;
    if (!latest || at >= latest.at) latest = { row: completion, at };
  });
  return latest ? (latest as { row: T }).row : null;
};

/** Whether the participant completed the task at least once (approved rows only). */
export const hasApprovedCompletion = (entryMethodId: number, completions: readonly EntryCompletionInput[]): boolean =>
  completions.some((c) => isCompletionOf(c, entryMethodId) && isApprovedCompletion(c));

// ---------------------------------------------------------------------------------------------
// Feature 008: link actions without URL and the answer actions
// ---------------------------------------------------------------------------------------------

/** Entry fields read by `isEntryShownToParticipant` (`EntryMethodData` satisfies it). */
export interface EntryVisibilityInput {
  entryType: number;
  /** `targetUrl` */
  url: string | null;
}

/**
 * Whether the task is offered on the public page and the widget (research R9): a link action
 * without URL (legacy seed rows, e.g. Instagram created before feature 008) is refused by the
 * server, so its card is hidden until the organizer sets the link. The builder preview shows it.
 */
export const isEntryShownToParticipant = (entry: EntryVisibilityInput): boolean => {
  const kind = getEntryActionKind(entry.entryType);
  // Instagram (components.md §37.6): a profile/post task without target (legacy data) is hidden; the
  // "Publicar post" (57) target is optional (hashtags alone are enough).
  if (kind === 'instagram') return entry.entryType === ENTRY_ACTION_TYPE.INSTAGRAM_PUBLISH_POST || !!entry.url?.trim();
  return kind !== 'link' || !!entry.url?.trim();
};

/**
 * Refusals answered inside the card (inline message in `aria-live`), not with a toast
 * (components.md §27.2): the participant fixes the value or waits.
 */
export const ANSWER_REFUSAL_CODES: ReadonlySet<string> = new Set([
  'WRONG_CODE',
  'TOO_MANY_ATTEMPTS',
  'INVALID_ANSWER',
  'INVALID_WALLET',
]);

export const isAnswerRefusal = (code: string | null | undefined): boolean => !!code && ANSWER_REFUSAL_CODES.has(code);

/** Wait used when `TOO_MANY_ATTEMPTS` comes without `retryAfterSeconds` (10 minutes, FR-005). */
export const DEFAULT_RETRY_AFTER_SECONDS = 600;

/** `complete-entry` result → what the card needs (`ok`, `code`, `retryAfterSeconds`). */
export const toCompletionOutcome = (result: {
  sucesso: boolean;
  code?: string | null;
  retryAfterSeconds?: number | null;
  erros?: string[] | null;
}): EntryCompletionOutcome => {
  if (result.sucesso) return { ok: true };
  const retry = result.code === 'TOO_MANY_ATTEMPTS'
    ? (typeof result.retryAfterSeconds === 'number' && result.retryAfterSeconds > 0 ? result.retryAfterSeconds : DEFAULT_RETRY_AFTER_SECONDS)
    : null;
  const outcome: EntryCompletionOutcome = { ok: false, code: result.code ?? null, retryAfterSeconds: retry };
  if (Array.isArray(result.erros) && result.erros.length > 0) outcome.erros = result.erros;
  return outcome;
};

/**
 * Refusals of the level 3 cards answered inside the card (feature 009, components.md §31): the
 * page shows no toast for them.
 */
export const LEVEL3_INLINE_REFUSAL_CODES: ReadonlySet<string> = new Set([
  'FILE_REQUIRED',
  'INVALID_FILE_TYPE',
  'FILE_TOO_LARGE',
  'INVALID_SURVEY',
  'CONSENT_REQUIRED',
  'EMAIL_REQUIRED',
  'LOYALTY_NOT_ELIGIBLE',
]);

/**
 * Refusals of feature 010 answered by the page state, not by a toast: `EMAIL_NOT_CONFIRMED` moves the
 * cards to `waitingEmail` (components.md §36.3).
 */
export const EMAIL_INLINE_REFUSAL_CODES: ReadonlySet<string> = new Set(['EMAIL_NOT_CONFIRMED']);

/** Whether the card shows the refusal itself (answer actions, level 3 forms and the e-mail rule). */
export const isInlineRefusal = (code: string | null | undefined): boolean =>
  isAnswerRefusal(code)
  || (!!code && (LEVEL3_INLINE_REFUSAL_CODES.has(code) || EMAIL_INLINE_REFUSAL_CODES.has(code)));

/** States shown as "done" (counted in "N de M concluídas"). */
export const DONE_STATES: ReadonlySet<EntryMethodStateName> = new Set<EntryMethodStateName>([
  'done', 'doneToday', 'referralCapped', 'inviteCapped',
]);

/** Invites sent by e-mail that earned points (one approved row of the task 51 per invite). */
export const countEmailInvites = (entryMethodId: number, completions: readonly EntryCompletionInput[]): number =>
  completions.filter((c) => isCompletionOf(c, entryMethodId) && isApprovedCompletion(c)).length;

/**
 * `INVALID_SURVEY` messages of the server (`"q1: mensagem"`) by question id. Messages without a
 * known prefix are returned in `other`.
 */
export const splitSurveyErrors = (
  erros: readonly string[] | null | undefined,
  questionIds: readonly string[],
): { byQuestion: Map<string, string>; other: string[] } => {
  const byQuestion = new Map<string, string>();
  const other: string[] = [];
  const known = new Set(questionIds);
  (erros ?? []).forEach((message) => {
    const match = /^\s*([A-Za-z0-9_-]{1,20})\s*:\s*(.*)$/s.exec(message);
    if (match && known.has(match[1])) {
      if (!byQuestion.has(match[1])) byQuestion.set(match[1], match[2].trim());
    } else {
      other.push(message);
    }
  });
  return { byQuestion, other };
};

/** One completion with the answer kept by the server (`ClientEntry` satisfies it). */
export interface CompletionValueInput extends EntryCompletionInput {
  value: string | null;
}

/**
 * Latest answer of each task (`entryMethodId` → value), for the "Sua resposta" recap of a done
 * card. Completions without value (link, custom, calendar) are skipped.
 */
export const latestCompletionValues = (completions: readonly CompletionValueInput[]): Map<number, string> => {
  const latest = new Map<number, { value: string; at: number }>();
  completions.forEach((completion, index) => {
    if (completion.entryMethodId === null || !completion.value) return;
    const parsed = parseUtcDate(completion.completedAt);
    // Rows without date keep their list order (later rows win).
    const at = Number.isNaN(parsed) ? index : parsed;
    const current = latest.get(completion.entryMethodId);
    if (!current || at >= current.at) latest.set(completion.entryMethodId, { value: completion.value, at });
  });
  return new Map([...latest].map(([id, item]): [number, string] => [id, item.value]));
};

export default getEntryMethodState;
