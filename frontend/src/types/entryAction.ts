/** Entry action catalog types (backend enum `EntryActionType`, data-model §3/§4). */
import type { IconDefinition } from '@fortawesome/fontawesome-svg-core';

/** Group shown in the "choose action" picker (i18n `entryActions.categories.<category>`). */
export type EntryActionCategory = 'social' | 'engagement' | 'purchase' | 'other';

/**
 * How an available action is completed (feature 008, data-model §1):
 * - `link`: opens the organizer link and credits (honor system, same as VisitPage);
 * - `custom`: instruction + "Fiz" (optional link);
 * - `question`, `secretCode`, `wallet`: the participant types an answer (`entryValue`);
 * - `calendar`: adds the event to the participant's calendar (.ics / Google) and credits.
 */
export type EntryActionKind = 'link' | 'custom' | 'question' | 'secretCode' | 'wallet' | 'calendar';

/** Type-specific form fields, beyond label/points/daily/mandatory/unlock. */
export type EntryActionExtraField =
  | 'targetUrl'
  | 'instructions'
  | 'entryLabel'
  | 'entryValue'
  | 'eventStartAt'
  | 'eventEndAt';

export interface EntryActionDefinition {
  /** `EntryActionType` value (persisted as `campaign_entries.entry_type`). */
  type: number;
  /** i18n key: `entryActions.<key>.name` / `entryActions.<key>.defaultLabel`. */
  key: string;
  category: EntryActionCategory;
  icon: IconDefinition;
  /** Enabled in this release (mirror of backend `EntryActionTypes.Enabled`); others show "Em breve". */
  available: boolean;
  /** Completion mechanism; `null` for the actions not enabled yet (levels 3 and 4). */
  kind: EntryActionKind | null;
  /** i18n key of the button text (`entryActions.<key>.cta`); `null` when not available. */
  ctaKey: string | null;
  extraFields: EntryActionExtraField[];
}

export interface EntryActionCategoryGroup {
  category: EntryActionCategory;
  actions: EntryActionDefinition[];
}
