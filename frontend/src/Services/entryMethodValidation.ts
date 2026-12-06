/**
 * Local validation of the entry actions edited in the campaign builder. Mirrors the backend
 * `CampaignEntryValidator` (contracts/entry-methods-api.md §1 and data-model §3 of feature 008);
 * the API stays the authority.
 */
import type { EntryMethodFormItem } from '../types/campaignEntry';
import { ENTRY_ACTION_TYPE, getEntryAction, getEntryActionKind, isEntryActionAvailable } from './entryActionCatalog';

export const ENTRY_TITLE_MAX_LENGTH = 300;
export const ENTRY_URL_MAX_LENGTH = 500;
/** Instruction (6) and code hint (8) */
export const ENTRY_INSTRUCTIONS_MAX_LENGTH = 500;
/** Question (7) */
export const ENTRY_QUESTION_MAX_LENGTH = 300;
/** Secret code (8) */
export const ENTRY_CODE_MAX_LENGTH = 100;
/** Wallet network (22) */
export const ENTRY_NETWORK_MAX_LENGTH = 60;
/** Event title (49) */
export const ENTRY_EVENT_TITLE_MAX_LENGTH = 300;

export type EntryMethodField =
  | 'entryType'
  | 'title'
  | 'entries'
  | 'targetUrl'
  | 'unlockAfterPoints'
  | 'instructions'
  | 'entryLabel'
  | 'entryValue'
  | 'eventStartAt'
  | 'eventEndAt';

/** i18n key suffix of each error (`campaignBuilder.entries.errors.<code>`). */
export type EntryMethodErrorCode =
  | 'typeUnavailable'
  | 'titleRequired'
  | 'titleTooLong'
  | 'pointsMin'
  | 'urlRequired'
  | 'linkRequired'
  | 'urlInvalid'
  | 'urlTooLong'
  | 'unlockMin'
  | 'instructionsRequired'
  | 'instructionsTooLong'
  | 'questionRequired'
  | 'questionTooLong'
  | 'codeRequired'
  | 'codeTooLong'
  | 'codeSpaces'
  | 'networkTooLong'
  | 'eventTitleTooLong'
  | 'eventEndBeforeStart'
  | 'eventDateRequired';

export type EntryMethodErrors = Partial<Record<EntryMethodField, EntryMethodErrorCode>>;

/** Campaign data some rules depend on ("Adicionar à agenda" without dates uses the campaign end). */
export interface EntryValidationContext {
  /** Campaign end (`basic.endTime`); empty = no end */
  campaignEndTime?: string | null;
}

/** Whether the type asks for a `targetUrl` (required for the link actions, optional for type 6). */
export const needsTargetUrl = (entryType: number): boolean =>
  getEntryAction(entryType)?.extraFields.includes('targetUrl') ?? entryType === ENTRY_ACTION_TYPE.VISIT_PAGE;

/** Whether the `targetUrl` is required (every level 1 "link" action). */
export const requiresTargetUrl = (entryType: number): boolean => getEntryActionKind(entryType) === 'link';

/** Absolute http/https URL. */
export const isHttpUrl = (value: string): boolean => {
  try {
    const url = new URL(value);
    return (url.protocol === 'http:' || url.protocol === 'https:') && url.hostname.length > 0;
  } catch {
    return false;
  }
};

const urlError = (url: string): EntryMethodErrorCode | null => {
  if (url.length > ENTRY_URL_MAX_LENGTH) return 'urlTooLong';
  if (!isHttpUrl(url)) return 'urlInvalid';
  return null;
};

/** Errors of one item (empty object = valid). */
export const validateEntryMethod = (item: EntryMethodFormItem, context: EntryValidationContext = {}): EntryMethodErrors => {
  const errors: EntryMethodErrors = {};
  if (!isEntryActionAvailable(item.entryType)) errors.entryType = 'typeUnavailable';

  const title = item.title.trim();
  if (!title) errors.title = 'titleRequired';
  else if (title.length > ENTRY_TITLE_MAX_LENGTH) errors.title = 'titleTooLong';

  if (!Number.isInteger(item.entries) || item.entries < 1) errors.entries = 'pointsMin';

  // A mandatory action is always unlocked: the field is disabled and sent as 0.
  if (!item.mandatory && (!Number.isInteger(item.unlockAfterPoints) || item.unlockAfterPoints < 0)) {
    errors.unlockAfterPoints = 'unlockMin';
  }

  const url = item.targetUrl.trim();
  const instructions = (item.instructions ?? '').trim();
  const label = (item.entryLabel ?? '').trim();

  switch (getEntryActionKind(item.entryType)) {
    case 'link': {
      // VisitPage keeps its "URL da página" texts; the other link actions ask for "o link".
      if (!url) errors.targetUrl = item.entryType === ENTRY_ACTION_TYPE.VISIT_PAGE ? 'urlRequired' : 'linkRequired';
      else {
        const error = urlError(url);
        if (error) errors.targetUrl = error;
      }
      break;
    }
    case 'custom': {
      if (!instructions) errors.instructions = 'instructionsRequired';
      else if (instructions.length > ENTRY_INSTRUCTIONS_MAX_LENGTH) errors.instructions = 'instructionsTooLong';
      if (url) {
        const error = urlError(url);
        if (error) errors.targetUrl = error;
      }
      break;
    }
    case 'question': {
      if (!label) errors.entryLabel = 'questionRequired';
      else if (label.length > ENTRY_QUESTION_MAX_LENGTH) errors.entryLabel = 'questionTooLong';
      break;
    }
    case 'secretCode': {
      // The code is sent as typed: the API refuses spaces at the ends (SECRET_CODE_SPACES).
      const code = item.entryValue ?? '';
      if (!code.trim()) errors.entryValue = 'codeRequired';
      else if (code.length > ENTRY_CODE_MAX_LENGTH) errors.entryValue = 'codeTooLong';
      else if (code !== code.trim()) errors.entryValue = 'codeSpaces';
      if (instructions.length > ENTRY_INSTRUCTIONS_MAX_LENGTH) errors.instructions = 'instructionsTooLong';
      break;
    }
    case 'wallet': {
      if (label.length > ENTRY_NETWORK_MAX_LENGTH) errors.entryLabel = 'networkTooLong';
      break;
    }
    case 'calendar': {
      if (label.length > ENTRY_EVENT_TITLE_MAX_LENGTH) errors.entryLabel = 'eventTitleTooLong';
      // Both are `datetime-local` values in the same timezone: the text order is the time order.
      const start = (item.eventStartAt ?? '').trim();
      const end = (item.eventEndAt ?? '').trim();
      if (start && end && end < start) errors.eventEndAt = 'eventEndBeforeStart';
      // Without an event end the campaign end is used; with neither the API refuses (EVENT_END_REQUIRED).
      // Only checked when the caller knows the campaign (`campaignEndTime` given, even if empty).
      else if (!end && context.campaignEndTime !== undefined && !(context.campaignEndTime ?? '').trim()) {
        errors.eventEndAt = 'eventDateRequired';
      }
      break;
    }
    default:
      break;
  }
  return errors;
};

export const isEntryMethodValid = (item: EntryMethodFormItem, context?: EntryValidationContext): boolean =>
  Object.keys(validateEntryMethod(item, context)).length === 0;

/** True when some item is invalid. */
export const hasEntryMethodErrors = (items: readonly EntryMethodFormItem[], context?: EntryValidationContext): boolean =>
  items.some((item) => !isEntryMethodValid(item, context));

/**
 * Sum of the points of the other items when the unlock threshold can never be reached, otherwise
 * null. A daily item among the others makes any threshold reachable over time (approved rule).
 */
export const unreachableUnlockTotal = (item: EntryMethodFormItem, items: readonly EntryMethodFormItem[]): number | null => {
  if (item.mandatory || !(item.unlockAfterPoints > 0)) return null;
  const others = items.filter((other) => other.key !== item.key);
  if (others.some((other) => other.daily)) return null;
  const total = others.reduce((sum, other) => sum + (Number.isFinite(other.entries) && other.entries > 0 ? other.entries : 0), 0);
  return item.unlockAfterPoints > total ? total : null;
};

/** Points a participant can earn (each daily item counted once), for the informative line. */
export const maxEntryPoints = (items: readonly EntryMethodFormItem[]): number =>
  items.reduce((sum, item) => sum + (Number.isFinite(item.entries) && item.entries > 0 ? item.entries : 0), 0);
