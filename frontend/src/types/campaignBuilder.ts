/** Campaign builder form state (in memory; nothing here is sent as is to the API). */

import type { EntryMethodFormItem } from './campaignEntry';
import type { ImageValue } from './image';
import type { BgImageMode, BgOverlay } from './campaign';

/** Step "Informações básicas". */
export interface BuilderBasicValues {
  /** Brand of the campaign (feature 014): required to save; `null`/missing = not chosen yet. */
  brandId?: number | null;
  title: string;
  description: string;
  /** `datetime-local` value (empty = not set) */
  startTime: string;
  endTime: string;
  timezone: string;
  /** 1 Sorteio, 2 Leaderboard, 3 Contest, 4 Cupom (see CampaignStatusBadge) */
  entryType: number;
  winnerCount: number;
  password: string;
}

/** Step "Login" (optional). Default: name and e-mail required, no e-mail verification. */
export interface BuilderLoginValues {
  nameRequired: boolean;
  emailRequired: boolean;
  phoneRequired: boolean;
  requireEmailVerification: boolean;
}

/** Step "Aparência" (optional). */
export interface BuilderAppearanceValues {
  themePrimaryColor: string;
  themeSecondaryColor: string;
  themeBgColor: string;
  themeFont: string;
  // Feature 015 (R7): no `logoImage` — the campaign logo is always the brand logo.
  /**
   * Cover (top of the page, widget and `og:image`), feature 007: `key` is what is saved (platform
   * key or unchanged legacy link), `url` what is shown. `null` = no cover (saved as '').
   */
  topImage: ImageValue | null;
  /** Page background image; same rules as the cover. */
  bgImage: ImageValue | null;
  /** Background mode (1 Cover, 2 Tile, 3 Fixed). Kept (and always saved) even without a background. */
  bgImageMode: BgImageMode;
  /** Layer over the background (0 None … 3 Strong). Kept (and always saved) even without a background. */
  bgOverlay: BgOverlay;
  customCss: string;
}

/** Step "Configurações" (optional). */
export interface BuilderSettingsValues {
  termsUrl: string;
  redirectUrl: string;
  geoCountries: string;
  blockVpn: boolean;
  welcomeEmailEnabled: boolean;
  welcomeEmailSubject: string;
  welcomeEmailBody: string;
  gaTrackingId: string;
  fbPixelId: string;
  tiktokPixelId: string;
  gtmId: string;
}

/** Prize being edited in the builder. */
export interface PrizeFormItem {
  key: number;
  /** Set for prizes loaded from the server (edit mode): updated instead of inserted again. */
  prizeId?: number;
  /** Server value, kept on update (the form has no field for it). */
  minEntriesRequired?: number | null;
  title: string;
  description: string;
  /** Prize image (feature 007): only `key` is saved; `null` = no image (saved as ''). */
  image: ImageValue | null;
  quantity: number;
  prizeType: number;
  couponCode: string;
  sortOrder: number;
}

/** Everything the organizer filled in, used by the review and by the preview (research R11). */
export interface CampaignBuilderFormState {
  basic: BuilderBasicValues;
  login: BuilderLoginValues;
  appearance: BuilderAppearanceValues;
  settings: BuilderSettingsValues;
  entryItems: EntryMethodFormItem[];
  prizeItems: PrizeFormItem[];
}

/** Typed setter of one field of a step's values. */
export type BuilderFieldSetter<T> = <K extends keyof T>(field: K, value: T[K]) => void;
