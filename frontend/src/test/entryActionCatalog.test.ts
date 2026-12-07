// T017 (US1, feature 008) + T009 (feature 009): entry action catalog — 47 available actions
// (36 links + 5 answers + 6 level 3), only the store integrations (14, 15) still "Em breve", the CTA
// texts in the three languages and the link validation.
import pt from '../../public/locales/pt/translation.json';
import en from '../../public/locales/en/translation.json';
import es from '../../public/locales/es/translation.json';
import {
  ANSWER_TYPES, ENABLED_TYPES, ENTRY_ACTION_CATALOG, ENTRY_ACTION_TYPE, LINK_TYPES, entryActionTileStyle,
  getEntryAction, getEntryActionKind, hasExtraField, isEntryActionAvailable, isModeratedEntryAction,
  isOnceOnlyEntryAction,
} from '../Services/entryActionCatalog';
import { validateEntryMethod } from '../Services/entryMethodValidation';
import { isEntryShownToParticipant } from '../Services/entryMethodState';
import type { EntryMethodFormItem } from '../types/campaignEntry';

/** Mirror of backend `EntryActionTypes.LinkTypes`. */
const BACKEND_LINK_TYPES = [
  1, 2, 9, 10, 11, 12, 13, 17, 18, 19, 20, 21,
  23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40, 41, 42, 43, 44, 45, 48,
];
/** Level 4 (store integrations): not available yet. */
const UNAVAILABLE_TYPES = [14, 15];
/** Level 3 actions with their own flow (feature 009). */
const LEVEL3_TYPES = [3, 4, 5, 16, 46, 47];
/** The 9 refusal codes of feature 009 (research R11). */
const LEVEL3_ERROR_CODES = [
  'FILE_REQUIRED', 'INVALID_FILE_TYPE', 'FILE_TOO_LARGE', 'SUBMISSION_PENDING', 'REFERRAL_AUTOMATIC',
  'INVALID_SURVEY', 'CONSENT_REQUIRED', 'EMAIL_REQUIRED', 'LOYALTY_NOT_ELIGIBLE',
];

type Locale = {
  entryActions: Record<string, { cta?: string; urlPlaceholder?: string; name: string }>;
  entryMethod: { errors: Record<string, string> };
};
const LOCALES: Array<[string, Locale]> = [['pt', pt as unknown as Locale], ['en', en as unknown as Locale], ['es', es as unknown as Locale]];

const item = (overrides: Partial<EntryMethodFormItem> = {}): EntryMethodFormItem => ({
  key: 'a',
  entryType: ENTRY_ACTION_TYPE.INSTAGRAM_FOLLOW,
  title: 'Siga-nos no Instagram',
  entries: 1,
  daily: false,
  mandatory: false,
  unlockAfterPoints: 0,
  targetUrl: 'https://instagram.com/viralt',
  ...overrides,
});

describe('entry action catalog (feature 008)', () => {
  it('has 47 available actions, mirroring the backend Enabled set', () => {
    const available = ENTRY_ACTION_CATALOG.filter((action) => action.available).map((action) => action.type);
    expect(available).toHaveLength(47);
    expect(ENABLED_TYPES.size).toBe(47);
    expect([...ENABLED_TYPES].sort((a, b) => a - b))
      .toEqual([...BACKEND_LINK_TYPES, 6, 7, 8, 22, 49, ...LEVEL3_TYPES].sort((a, b) => a - b));
    expect([...LINK_TYPES].sort((a, b) => a - b)).toEqual(BACKEND_LINK_TYPES);
    expect([...ANSWER_TYPES].sort((a, b) => a - b)).toEqual([7, 8, 22, 46]);
    expect(ENTRY_ACTION_CATALOG.filter((action) => !action.available).map((action) => action.type)).toEqual(UNAVAILABLE_TYPES);
  });

  it.each(UNAVAILABLE_TYPES)('keeps type %i (level 4) as "Em breve", without kind or CTA', (type) => {
    const action = getEntryAction(type);
    expect(action?.available).toBe(false);
    expect(action?.kind).toBeNull();
    expect(action?.ctaKey).toBeNull();
    expect(action?.extraFields).toEqual([]);
    expect(action?.onceOnly).toBe(false);
    expect(action?.moderated).toBe(false);
    expect(isEntryActionAvailable(type)).toBe(false);
  });

  it('maps the level 3 actions to their kind and own fields (feature 009)', () => {
    expect(getEntryActionKind(3)).toBe('referral');
    expect(getEntryAction(3)?.extraFields).toEqual(['referralLimit']);
    expect(getEntryActionKind(4)).toBe('newsletter');
    expect(getEntryAction(4)?.extraFields).toEqual(['consentText']);
    expect(getEntryActionKind(5)).toBe('upload');
    expect(getEntryAction(5)?.extraFields).toEqual(['instructions']);
    expect(getEntryActionKind(16)).toBe('purchase');
    expect(getEntryAction(16)?.extraFields).toEqual(['instructions', 'orderNumberLabel']);
    expect(getEntryActionKind(46)).toBe('survey');
    expect(getEntryAction(46)?.extraFields).toEqual(['instructions', 'survey']);
    expect(getEntryActionKind(47)).toBe('loyalty');
    expect(getEntryAction(47)?.extraFields).toEqual(['minPreviousCampaigns']);
    LEVEL3_TYPES.forEach((type) => {
      const action = getEntryAction(type)!;
      expect(action.available).toBe(true);
      expect(action.ctaKey).toBe(`entryActions.${action.key}.cta`);
    });
  });

  it('persists the consent text (4) and the order number label (16) in entryLabel', () => {
    expect(hasExtraField(4, 'entryLabel')).toBe(true);
    expect(hasExtraField(16, 'entryLabel')).toBe(true);
    expect(hasExtraField(3, 'entryLabel')).toBe(false);
    expect(hasExtraField(5, 'entryLabel')).toBe(false);
    expect(hasExtraField(46, 'entryLabel')).toBe(false);
    expect(hasExtraField(47, 'entryLabel')).toBe(false);
  });

  it('forbids "Diária" only for referral, newsletter and loyalty (OnceOnlyTypes)', () => {
    const onceOnly = ENTRY_ACTION_CATALOG.filter((action) => action.onceOnly).map((action) => action.type);
    expect(onceOnly).toEqual([3, 4, 47]);
    expect(isOnceOnlyEntryAction(ENTRY_ACTION_TYPE.REFER_A_FRIEND)).toBe(true);
    expect(isOnceOnlyEntryAction(ENTRY_ACTION_TYPE.SURVEY)).toBe(false);
    expect(isOnceOnlyEntryAction(999)).toBe(false);
  });

  it('moderates only upload and manual purchase (ModeratedTypes)', () => {
    const moderated = ENTRY_ACTION_CATALOG.filter((action) => action.moderated).map((action) => action.type);
    expect(moderated).toEqual([5, 16]);
    expect(isModeratedEntryAction(ENTRY_ACTION_TYPE.UPLOAD_FILE)).toBe(true);
    expect(isModeratedEntryAction(ENTRY_ACTION_TYPE.LOYALTY_BONUS)).toBe(false);
    expect(isModeratedEntryAction(999)).toBe(false);
  });

  it('gives every link action kind "link", the targetUrl field and its CTA key', () => {
    BACKEND_LINK_TYPES.forEach((type) => {
      const action = getEntryAction(type)!;
      expect(action.kind).toBe('link');
      expect(action.extraFields).toEqual(['targetUrl']);
      expect(action.ctaKey).toBe(`entryActions.${action.key}.cta`);
    });
  });

  it('maps the answer actions to their kind and own fields', () => {
    expect(getEntryActionKind(6)).toBe('custom');
    expect(getEntryAction(6)?.extraFields).toEqual(['instructions', 'targetUrl']);
    expect(getEntryActionKind(7)).toBe('question');
    expect(getEntryAction(7)?.extraFields).toEqual(['entryLabel']);
    expect(getEntryActionKind(8)).toBe('secretCode');
    expect(getEntryAction(8)?.extraFields).toEqual(['entryValue', 'instructions']);
    expect(getEntryActionKind(22)).toBe('wallet');
    expect(getEntryAction(22)?.extraFields).toEqual(['entryLabel']);
    expect(getEntryActionKind(49)).toBe('calendar');
    expect(getEntryAction(49)?.extraFields).toEqual(['entryLabel', 'eventStartAt', 'eventEndAt']);
  });

  it.each(LOCALES)('has the CTA (≤ 30 characters) of every available action in %s', (_language, locale) => {
    ENTRY_ACTION_CATALOG.filter((action) => action.available).forEach((action) => {
      const cta = locale.entryActions[action.key]?.cta;
      expect(cta, `${action.key}.cta`).toBeTruthy();
      expect(cta!.length, `${action.key}.cta`).toBeLessThanOrEqual(30);
      if (action.kind === 'link' && action.type !== ENTRY_ACTION_TYPE.VISIT_PAGE) {
        expect(locale.entryActions[action.key]?.urlPlaceholder, `${action.key}.urlPlaceholder`).toMatch(/^https:\/\//);
      }
    });
  });

  it.each(LOCALES)('has the level 3 CTAs and refusal messages in %s', (language, locale) => {
    LEVEL3_TYPES.forEach((type) => {
      const key = getEntryAction(type)!.key;
      expect(locale.entryActions[key]?.cta, `${key}.cta`).toBeTruthy();
    });
    LEVEL3_ERROR_CODES.forEach((code) => {
      expect(locale.entryMethod.errors[code], `entryMethod.errors.${code}`).toBeTruthy();
    });
    expect(locale.entryMethod.errors.FILE_TOO_LARGE).toContain('10 MB');
    expect(locale.entryMethod.errors.INVALID_FILE_TYPE).toMatch(/JPG.*PNG.*WEBP.*GIF.*PDF/);
    if (language === 'pt') {
      // CTAs of the approved design (components.md §31.1).
      expect(locale.entryActions.referAFriend.cta).toBe('Indicar amigos');
      expect(locale.entryActions.newsletterSubscription.cta).toBe('Assinar a newsletter');
      expect(locale.entryActions.uploadFile.cta).toBe('Enviar arquivo');
      expect(locale.entryActions.manualPurchase.cta).toBe('Enviar comprovante');
      expect(locale.entryActions.survey.cta).toBe('Responder pesquisa');
      expect(locale.entryActions.loyaltyBonus.cta).toBe('Resgatar bônus');
    }
  });

  it('uses the platform color for brand tiles and the category token otherwise', () => {
    expect(entryActionTileStyle(getEntryAction(ENTRY_ACTION_TYPE.INSTAGRAM_FOLLOW)!)).toEqual({
      background: 'var(--color-platform-instagram)',
      color: 'var(--color-platform-instagram-ink)',
    });
    expect(entryActionTileStyle(getEntryAction(ENTRY_ACTION_TYPE.SECRET_CODE)!)).toEqual({
      background: 'var(--color-accent)',
      color: 'var(--color-accent-foreground)',
    });
  });
});

describe('link validation (T013)', () => {
  it('requires the link for every link action (not only VisitPage)', () => {
    expect(validateEntryMethod(item({ targetUrl: '' })).targetUrl).toBe('linkRequired');
    expect(validateEntryMethod(item({ entryType: ENTRY_ACTION_TYPE.YOUTUBE, targetUrl: '  ' })).targetUrl).toBe('linkRequired');
    // VisitPage keeps its own "URL da página" message.
    expect(validateEntryMethod(item({ entryType: ENTRY_ACTION_TYPE.VISIT_PAGE, targetUrl: '' })).targetUrl).toBe('urlRequired');
  });

  it('refuses relative, non-http and too long links; accepts an absolute https link', () => {
    expect(validateEntryMethod(item({ targetUrl: 'instagram.com/viralt' })).targetUrl).toBe('urlInvalid');
    expect(validateEntryMethod(item({ targetUrl: 'ftp://instagram.com/viralt' })).targetUrl).toBe('urlInvalid');
    expect(validateEntryMethod(item({ targetUrl: `https://instagram.com/${'a'.repeat(500)}` })).targetUrl).toBe('urlTooLong');
    expect(validateEntryMethod(item())).toEqual({});
  });

  it('refuses the actions of level 4 and no longer the level 3 ones', () => {
    expect(validateEntryMethod(item({ entryType: 14, targetUrl: '' })).entryType).toBe('typeUnavailable');
    expect(validateEntryMethod(item({ entryType: 15, targetUrl: '' })).entryType).toBe('typeUnavailable');
    expect(validateEntryMethod(item({ entryType: 3, targetUrl: '' })).entryType).toBeUndefined();
  });
});

describe('isEntryShownToParticipant (research R9)', () => {
  it('hides a link task without URL (legacy seed) and keeps the others', () => {
    expect(isEntryShownToParticipant({ entryType: ENTRY_ACTION_TYPE.INSTAGRAM_FOLLOW, url: null })).toBe(false);
    expect(isEntryShownToParticipant({ entryType: ENTRY_ACTION_TYPE.INSTAGRAM_FOLLOW, url: '  ' })).toBe(false);
    expect(isEntryShownToParticipant({ entryType: ENTRY_ACTION_TYPE.INSTAGRAM_FOLLOW, url: 'https://instagram.com/x' })).toBe(true);
    // Answer actions do not need a link; the custom action's link is optional.
    expect(isEntryShownToParticipant({ entryType: ENTRY_ACTION_TYPE.BONUS_FORM_FIELD, url: null })).toBe(true);
    expect(isEntryShownToParticipant({ entryType: ENTRY_ACTION_TYPE.CREATE_YOUR_OWN, url: null })).toBe(true);
  });
});
