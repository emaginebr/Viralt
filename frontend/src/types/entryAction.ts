/** Entry action catalog types (backend enum `EntryActionType`, data-model §3/§4). */
import type { IconDefinition } from '@fortawesome/fontawesome-svg-core';

/** Group shown in the "choose action" picker (i18n `entryActions.categories.<category>`). */
export type EntryActionCategory = 'social' | 'engagement' | 'purchase' | 'other';

/** Type-specific form fields, beyond label/points/daily/mandatory/unlock. */
export type EntryActionExtraField = 'targetUrl';

export interface EntryActionDefinition {
  /** `EntryActionType` value (persisted as `campaign_entries.entry_type`). */
  type: number;
  /** i18n key: `entryActions.<key>.name` / `entryActions.<key>.defaultLabel`. */
  key: string;
  category: EntryActionCategory;
  icon: IconDefinition;
  /** Enabled in this release (only `visitPage`); others show "Em breve". */
  available: boolean;
  extraFields: EntryActionExtraField[];
}

export interface EntryActionCategoryGroup {
  category: EntryActionCategory;
  actions: EntryActionDefinition[];
}
