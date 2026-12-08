/** Entry action catalog types (backend enum `EntryActionType`, data-model §3/§4). */
import type { IconDefinition } from '@fortawesome/fontawesome-svg-core';

/** Group shown in the "choose action" picker (i18n `entryActions.categories.<category>`). */
export type EntryActionCategory = 'instagram' | 'social' | 'engagement' | 'purchase' | 'other';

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
 *
 * E-mail actions (feature 010, data-model §Tipos de ação):
 * - `confirmEmail` (50): the participant confirms the e-mail through the link sent to it (no own
 *   field; once only; may be mandatory);
 * - `emailInvite` (51): the participant invites friends by e-mail (up to 5 per send); `referralLimit`
 *   is reused as "Convites que pontuam" (1–20, empty = 20); once only and never mandatory.
 *
 * Instagram actions (feature 011, research R11):
 * - `instagram` (2, 52–57): profile or post target and own fields per type; the participant opens
 *   Instagram and then confirms with "Já fiz" (points right away, like a link).
 */
export type EntryActionKind =
  | 'instagram'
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
  | 'loyalty'
  | 'confirmEmail'
  | 'emailInvite';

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
  | 'minPreviousCampaigns'
  // Feature 011 (research R11): `profile`/`post` are stored in `targetUrl`, `keyword`/`hashtags` in
  // `entryLabel`; `minMentions` (55) has its own column.
  | 'profile'
  | 'post'
  | 'keyword'
  | 'minMentions'
  | 'hashtags';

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
  /**
   * "Diária" is forbidden (backend `EntryActionTypes.OnceOnlyTypes`: 3, 4, 47, 50, 51 and the
   * Instagram 2, 53, 54, 55). Comes from the type, not from the kind (feature 011).
   */
  onceOnly: boolean;
  /** "Obrigatória" is forbidden (server rules: referral 3 and e-mail invite 51); the checkbox is disabled. */
  mandatoryForbidden: boolean;
  /** Completion is reviewed by the organizer (backend `EntryActionTypes.ModeratedTypes`: 5, 16). */
  moderated: boolean;
}

export interface EntryActionCategoryGroup {
  category: EntryActionCategory;
  actions: EntryActionDefinition[];
}
