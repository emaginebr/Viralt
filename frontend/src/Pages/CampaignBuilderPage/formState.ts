import { useCallback, type Dispatch, type SetStateAction } from 'react';
import { DEFAULT_ENTRY_TYPE, ENTRY_TYPE_DRAW } from '../../Components/CampaignStatusBadge';
import { hasEntryMethodErrors } from '../../Services/entryMethodValidation';
import type {
  BuilderAppearanceValues, BuilderBasicValues, BuilderFieldSetter, BuilderLoginValues, BuilderSettingsValues,
  CampaignBuilderFormState,
} from '../../types/campaignBuilder';

/** Builder steps, in order (contracts/builder-ui.md §1). */
export const BUILDER_STEPS = ['basic', 'entries', 'prizes', 'login', 'appearance', 'settings', 'review'] as const;
export type BuilderStepId = (typeof BUILDER_STEPS)[number];

/** Optional steps: "Opcional" badge, never an error and never blocking "Próximo". */
export const OPTIONAL_STEPS: ReadonlySet<string> = new Set<BuilderStepId>(['login', 'appearance', 'settings']);

export const DEFAULT_BASIC: BuilderBasicValues = {
  title: '',
  description: '',
  startTime: '',
  endTime: '',
  timezone: '',
  // New campaign: 1 = Sorteio (database default).
  entryType: DEFAULT_ENTRY_TYPE,
  winnerCount: 1,
  password: '',
};

/** Default of the optional "Login" step: name and e-mail required, no e-mail verification. */
export const DEFAULT_LOGIN: BuilderLoginValues = {
  nameRequired: true,
  emailRequired: true,
  phoneRequired: false,
  requireEmailVerification: false,
};

export const DEFAULT_APPEARANCE: BuilderAppearanceValues = {
  // Brand magenta (theme.css `--color-primary`): a new campaign starts with the brand look.
  themePrimaryColor: '#ff4f9a',
  themeSecondaryColor: '#10b981',
  // '' = "Padrão da marca": no organizer background (campaignTheme.isBrandDefaultBg).
  themeBgColor: '',
  themeFont: '',
  logoImage: '',
  customCss: '',
};

export const DEFAULT_SETTINGS: BuilderSettingsValues = {
  termsUrl: '',
  redirectUrl: '',
  geoCountries: '',
  blockVpn: false,
  welcomeEmailEnabled: false,
  welcomeEmailSubject: '',
  welcomeEmailBody: '',
  gaTrackingId: '',
  fbPixelId: '',
  tiktokPixelId: '',
  gtmId: '',
};

/** Something that blocks publishing, with the step that fixes it (contracts/builder-ui.md §1). */
export interface ReviewPending {
  /** i18n: `campaignBuilder.review.pending.<key>` */
  key: 'title' | 'entriesMissing' | 'entriesInvalid' | 'prizesMissing';
  step: BuilderStepId;
}

/**
 * Pendencies that block publishing: empty title, no entry action, an invalid entry action and,
 * for a draw ("Sorteio"), no prize. Optional steps never add a pendency.
 */
export const getReviewPendings = (
  form: Pick<CampaignBuilderFormState, 'basic' | 'entryItems' | 'prizeItems'>,
): ReviewPending[] => {
  const pendings: ReviewPending[] = [];
  if (!form.basic.title.trim()) pendings.push({ key: 'title', step: 'basic' });
  if (form.entryItems.length === 0) pendings.push({ key: 'entriesMissing', step: 'entries' });
  else if (hasEntryMethodErrors(form.entryItems)) pendings.push({ key: 'entriesInvalid', step: 'entries' });
  if (form.basic.entryType === ENTRY_TYPE_DRAW && form.prizeItems.length === 0) {
    pendings.push({ key: 'prizesMissing', step: 'prizes' });
  }
  return pendings;
};

/** Stable setter of one field of a step's values (`setBasic` → `setField('title', 'x')`). */
export const useFieldSetter = <T extends object>(setValues: Dispatch<SetStateAction<T>>): BuilderFieldSetter<T> =>
  useCallback(
    <K extends keyof T>(field: K, value: T[K]) => setValues((prev) => ({ ...prev, [field]: value })),
    [setValues],
  );
