/**
 * Local validation of the entry actions edited in the campaign builder. Mirrors the backend
 * `CampaignEntryValidator` (contracts/entry-methods-api.md §1); the API stays the authority.
 */
import type { EntryMethodFormItem } from '../types/campaignEntry';
import { ENTRY_ACTION_TYPE, getEntryAction, isEntryActionAvailable } from './entryActionCatalog';

export const ENTRY_TITLE_MAX_LENGTH = 300;
export const ENTRY_URL_MAX_LENGTH = 500;

export type EntryMethodField = 'entryType' | 'title' | 'entries' | 'targetUrl' | 'unlockAfterPoints';

/** i18n key suffix of each error (`campaignBuilder.entries.errors.<code>`). */
export type EntryMethodErrorCode =
  | 'typeUnavailable'
  | 'titleRequired'
  | 'titleTooLong'
  | 'pointsMin'
  | 'urlRequired'
  | 'urlInvalid'
  | 'urlTooLong'
  | 'unlockMin';

export type EntryMethodErrors = Partial<Record<EntryMethodField, EntryMethodErrorCode>>;

/** Whether the type asks for a `targetUrl` (VisitPage). */
export const needsTargetUrl = (entryType: number): boolean =>
  getEntryAction(entryType)?.extraFields.includes('targetUrl') ?? entryType === ENTRY_ACTION_TYPE.VISIT_PAGE;

/** Absolute http/https URL. */
export const isHttpUrl = (value: string): boolean => {
  try {
    const url = new URL(value);
    return (url.protocol === 'http:' || url.protocol === 'https:') && url.hostname.length > 0;
  } catch {
    return false;
  }
};

/** Errors of one item (empty object = valid). */
export const validateEntryMethod = (item: EntryMethodFormItem): EntryMethodErrors => {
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

  if (needsTargetUrl(item.entryType)) {
    const url = item.targetUrl.trim();
    if (!url) errors.targetUrl = 'urlRequired';
    else if (url.length > ENTRY_URL_MAX_LENGTH) errors.targetUrl = 'urlTooLong';
    else if (!isHttpUrl(url)) errors.targetUrl = 'urlInvalid';
  }
  return errors;
};

export const isEntryMethodValid = (item: EntryMethodFormItem): boolean =>
  Object.keys(validateEntryMethod(item)).length === 0;

/** True when some item is invalid. */
export const hasEntryMethodErrors = (items: readonly EntryMethodFormItem[]): boolean =>
  items.some((item) => !isEntryMethodValid(item));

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
