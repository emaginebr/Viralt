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
 *
 * Level 3 (feature 009, data-model §Conjuntos):
 * - `referral` (3): credited automatically when a friend signs up through the referral link (no
 *   "complete" button; optional `referralLimit`);
 * - `newsletter` (4): consent checkbox with the organizer text (`entryLabel`);
 * - `upload` (5): the participant sends a file (moderated: "Em análise" until approved);
 * - `purchase` (16): proof of purchase file + optional order number (moderated);
 * - `survey` (46): questionnaire (`survey`);
 * - `loyalty` (47): bonus for who took part in `minPreviousCampaigns` earlier campaigns.
 */
export type EntryActionKind =
  | 'link'
  | 'custom'
  | 'question'
  | 'secretCode'
  | 'wallet'
  | 'calendar'
  | 'referral'
  | 'newsletter'
  | 'upload'
  | 'purchase'
  | 'survey'
  | 'loyalty';

/**
 * Type-specific form fields, beyond label/points/daily/mandatory/unlock. `consentText` (4) and
 * `orderNumberLabel` (16) are stored in `entryLabel`; `survey` is the questionnaire editor (46).
 */
export type EntryActionExtraField =
  | 'targetUrl'
  | 'instructions'
  | 'entryLabel'
  | 'entryValue'
  | 'eventStartAt'
  | 'eventEndAt'
  | 'referralLimit'
  | 'consentText'
  | 'orderNumberLabel'
  | 'survey'
  | 'minPreviousCampaigns';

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
  /** "Diária" is forbidden (backend `EntryActionTypes.OnceOnlyTypes`: 3, 4, 47); the checkbox is disabled. */
  onceOnly: boolean;
  /** Completion is reviewed by the organizer (backend `EntryActionTypes.ModeratedTypes`: 5, 16). */
  moderated: boolean;
}

export interface EntryActionCategoryGroup {
  category: EntryActionCategory;
  actions: EntryActionDefinition[];
}
