import { parseUtcDate } from './apiHelpers';
import { getEntryActionKind, isEntryActionAvailable } from './entryActionCatalog';
import type { EntryCompletionOutcome } from '../types/campaignEntry';

/**
 * Participant-side state of an entry action (data-model §6). The server applies the same rules
 * (research R5–R7); this only mirrors them for the UI.
 */
export type EntryMethodStateName = 'closed' | 'waitingMandatory' | 'locked' | 'doneToday' | 'done' | 'available';

/** Fallback when the campaign timezone is empty or not a valid IANA id (research R6). */
export const DEFAULT_CAMPAIGN_TIMEZONE = 'America/Sao_Paulo';

/** Rule fields of an entry action (`EntryMethodData` of the public page satisfies it). */
export interface EntryMethodRuleInput {
  entryMethodId: number;
  daily: boolean;
  mandatory: boolean;
  /** 0 = available from the start */
  unlockAfterPoints: number;
}

/** One completion row (`ClientEntry` of `publicService.getMyEntries` satisfies it). */
export interface EntryCompletionInput {
  /** `CampaignEntry.entryId` (null when the action was deleted) */
  entryMethodId: number | null;
  /** UTC `timestamp without time zone` (no `Z`) — or any ISO string with a zone designator */
  completedAt: string | null;
}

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

/**
 * True when some mandatory action has no completion yet (research R7: while this holds, only the
 * mandatory actions are available). A mandatory action of a type not enabled in this release
 * (e.g. legacy Instagram rows) never blocks the others, as on the server.
 */
export const hasPendingMandatory = (
  entries: readonly MandatoryRuleInput[],
  completions: readonly EntryCompletionInput[],
): boolean =>
  entries.some((entry) =>
    entry.mandatory
    && (entry.entryType === undefined || isEntryActionAvailable(entry.entryType))
    && !completions.some((c) => isCompletionOf(c, entry.entryMethodId)));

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

/**
 * State of an entry action for the participant. Rules are evaluated in the order of data-model §6;
 * the first that applies wins: closed → waitingMandatory → locked → doneToday → done → available.
 * "Today" is the calendar day in the campaign timezone; `completedAt` without zone is read as UTC.
 */
export const getEntryMethodState = ({
  entry, completions, totalPoints, hasPendingMandatory: pendingMandatory, campaignOpen, timezone, now,
}: EntryMethodStateInput): EntryMethodStateResult => {
  if (!campaignOpen) return { state: 'closed', pointsMissing: 0 };

  if (!entry.mandatory && pendingMandatory) return { state: 'waitingMandatory', pointsMissing: 0 };

  const threshold = Math.max(0, entry.unlockAfterPoints || 0);
  const points = Number.isFinite(totalPoints) ? totalPoints : 0;
  if (points < threshold) return { state: 'locked', pointsMissing: threshold - points };

  const own = completions.filter((c) => isCompletionOf(c, entry.entryMethodId));

  if (entry.daily) {
    const today = toCampaignLocalDate(now, timezone);
    const doneToday = today !== null && own.some((c) => {
      const completedAt = parseUtcDate(c.completedAt);
      return !Number.isNaN(completedAt) && toCampaignLocalDate(completedAt, timezone) === today;
    });
    return { state: doneToday ? 'doneToday' : 'available', pointsMissing: 0 };
  }

  return { state: own.length > 0 ? 'done' : 'available', pointsMissing: 0 };
};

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
export const isEntryShownToParticipant = (entry: EntryVisibilityInput): boolean =>
  getEntryActionKind(entry.entryType) !== 'link' || !!entry.url?.trim();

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
}): EntryCompletionOutcome => {
  if (result.sucesso) return { ok: true };
  const retry = result.code === 'TOO_MANY_ATTEMPTS'
    ? (typeof result.retryAfterSeconds === 'number' && result.retryAfterSeconds > 0 ? result.retryAfterSeconds : DEFAULT_RETRY_AFTER_SECONDS)
    : null;
  return { ok: false, code: result.code ?? null, retryAfterSeconds: retry };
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
