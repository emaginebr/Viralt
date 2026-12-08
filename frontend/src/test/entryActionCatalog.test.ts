// T017 (US1, feature 008) + T009 (feature 009) + T010 (feature 010): entry action catalog — 49
// available actions (36 links + 5 answers + 6 level 3 + 2 e-mail actions), only the store
// integrations (14, 15) still "Em breve", the CTA texts in the three languages and the link validation.
import pt from '../../public/locales/pt/translation.json';
import en from '../../public/locales/en/translation.json';
import es from '../../public/locales/es/translation.json';
import {
  ANSWER_TYPES, ENABLED_TYPES, ENTRY_ACTION_CATALOG, ENTRY_ACTION_TYPE, LINK_TYPES, SINGLE_PER_CAMPAIGN_TYPES,
  entryActionTileStyle, getEntryAction, getEntryActionKind, hasExtraField, isEntryActionAvailable,
  isMandatoryForbiddenEntryAction, isModeratedEntryAction, isOnceOnlyEntryAction, isSinglePerCampaignEntryAction,
} from '../Services/entryActionCatalog';
import { toEntryFormItem, toEntryPayload } from '../Pages/CampaignBuilderPage/formState';
import { validateEntryMethod } from '../Services/entryMethodValidation';
import { isEntryShownToParticipant } from '../Services/entryMethodState';
import type { EntryMethod, EntryMethodFormItem } from '../types/campaignEntry';

/** Mirror of backend `EntryActionTypes.LinkTypes` (35 types: the Instagram 2 left it in feature 011). */
const BACKEND_LINK_TYPES = [
  1, 9, 10, 11, 12, 13, 17, 18, 19, 20, 21,
  23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40, 41, 42, 43, 44, 45, 48,
];
/** Instagram actions (feature 011, backend `EntryActionTypes.InstagramTypes`). */
const INSTAGRAM_ACTION_TYPES = [2, 52, 53, 54, 55, 56, 57];
/** Level 4 (store integrations): not available yet. */
const UNAVAILABLE_TYPES = [14, 15];
/** Level 3 actions with their own flow (feature 009). */
const LEVEL3_TYPES = [3, 4, 5, 16, 46, 47];
/** The 9 refusal codes of feature 009 (research R11). */
const LEVEL3_ERROR_CODES = [
  'FILE_REQUIRED', 'INVALID_FILE_TYPE', 'FILE_TOO_LARGE', 'SUBMISSION_PENDING', 'REFERRAL_AUTOMATIC',
  'INVALID_SURVEY', 'CONSENT_REQUIRED', 'EMAIL_REQUIRED', 'LOYALTY_NOT_ELIGIBLE',
];
/** E-mail actions (feature 010): confirm e-mail and e-mail invite. */
const EMAIL_TYPES = [50, 51];
/** The refusal codes of feature 010 (contracts/api.md §2–§3). */
const EMAIL_ERROR_CODES = [
  'EMAIL_NOT_CONFIRMED', 'EMAIL_ALREADY_CONFIRMED', 'INVALID_CONFIRMATION_LINK', 'CONFIRMATION_LINK_EXPIRED',
  'CONFIRMATION_LINK_USED', 'CONFIRMATION_RATE_LIMITED', 'USE_INVITE_FORM', 'NO_INVITE_SENT',
];

type Locale = {
  entryActions: Record<string, {
    cta?: string; cta_other?: string; urlPlaceholder?: string; name: string; defaultLabel?: string;
  }>;
  entryMethod: { errors: Record<string, string> };
};
const LOCALES: Array<[string, Locale]> = [['pt', pt as unknown as Locale], ['en', en as unknown as Locale], ['es', es as unknown as Locale]];

const item = (overrides: Partial<EntryMethodFormItem> = {}): EntryMethodFormItem => ({
  key: 'a',
  entryType: ENTRY_ACTION_TYPE.TIKTOK,
  title: 'Siga-nos no TikTok',
  entries: 1,
  daily: false,
  mandatory: false,
  unlockAfterPoints: 0,
  targetUrl: 'https://tiktok.com/@viralt',
  ...overrides,
});

describe('entry action catalog (feature 008)', () => {
  it('has 55 available actions, mirroring the backend Enabled set', () => {
    const available = ENTRY_ACTION_CATALOG.filter((action) => action.available).map((action) => action.type);
    expect(available).toHaveLength(55);
    expect(ENABLED_TYPES.size).toBe(55);
    expect([...ENABLED_TYPES].sort((a, b) => a - b))
      .toEqual([
        ...BACKEND_LINK_TYPES, 6, 7, 8, 22, 49, ...LEVEL3_TYPES, ...EMAIL_TYPES, ...INSTAGRAM_ACTION_TYPES,
      ].sort((a, b) => a - b));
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
    expect(action?.mandatoryForbidden).toBe(false);
    expect(action?.moderated).toBe(false);
    expect(isEntryActionAvailable(type)).toBe(false);
  });

  it('maps the e-mail actions (feature 010): 50 without own field, 51 with the invite limit', () => {
    expect(ENTRY_ACTION_TYPE.CONFIRM_EMAIL).toBe(50);
    expect(ENTRY_ACTION_TYPE.EMAIL_INVITE).toBe(51);

    const confirm = getEntryAction(50)!;
    expect(confirm).toMatchObject({
      key: 'confirmEmail', kind: 'confirmEmail', available: true, extraFields: [],
      onceOnly: true, mandatoryForbidden: false, moderated: false, ctaKey: 'entryActions.confirmEmail.cta',
    });

    const invite = getEntryAction(51)!;
    expect(invite).toMatchObject({
      key: 'emailInvite', kind: 'emailInvite', available: true, extraFields: ['referralLimit'],
      onceOnly: true, mandatoryForbidden: true, moderated: false, ctaKey: 'entryActions.emailInvite.cta',
    });
    expect(hasExtraField(51, 'referralLimit')).toBe(true);
    expect(hasExtraField(50, 'referralLimit')).toBe(false);
    expect(hasExtraField(51, 'entryLabel')).toBe(false);
  });

  it('allows one referral, confirm e-mail and e-mail invite per campaign', () => {
    expect([...SINGLE_PER_CAMPAIGN_TYPES].sort((a, b) => a - b)).toEqual([3, 50, 51]);
    expect(isSinglePerCampaignEntryAction(50)).toBe(true);
    expect(isSinglePerCampaignEntryAction(ENTRY_ACTION_TYPE.SURVEY)).toBe(false);
  });

  it('forbids "Obrigatória" only for the referral and the e-mail invite', () => {
    const forbidden = ENTRY_ACTION_CATALOG.filter((action) => action.mandatoryForbidden).map((action) => action.type);
    expect(forbidden).toEqual([3, 51]);
    expect(isMandatoryForbiddenEntryAction(ENTRY_ACTION_TYPE.CONFIRM_EMAIL)).toBe(false);
    expect(isMandatoryForbiddenEntryAction(999)).toBe(false);
  });

  it('never saves the e-mail actions as daily, nor the e-mail invite as mandatory', () => {
    const base: Omit<EntryMethod, 'entryType'> = {
      entryId: 1, campaignId: 9, title: 'Tarefa', entries: 2, daily: true, mandatory: true,
      unlockAfterPoints: 0, sortOrder: 0, targetUrl: null, icon: null,
    };
    const confirm = toEntryPayload(toEntryFormItem({ ...base, entryType: 50 }, null), 9, 0, '');
    expect(confirm).toMatchObject({ daily: false, mandatory: true, referralLimit: null });
    const invite = toEntryPayload(toEntryFormItem({ ...base, entryType: 51, referralLimit: 7 }, null), 9, 0, '');
    expect(invite).toMatchObject({ daily: false, mandatory: false, referralLimit: 7 });
  });

  it('validates the e-mail invite limit from 1 to 20 (empty = 20)', () => {
    const invite = item({ entryType: 51, targetUrl: '' });
    expect(validateEntryMethod({ ...invite, referralLimit: null })).toEqual({});
    expect(validateEntryMethod({ ...invite, referralLimit: 1 })).toEqual({});
    expect(validateEntryMethod({ ...invite, referralLimit: 20 })).toEqual({});
    expect(validateEntryMethod({ ...invite, referralLimit: 0 }).referralLimit).toBe('inviteLimitRange');
    expect(validateEntryMethod({ ...invite, referralLimit: 21 }).referralLimit).toBe('inviteLimitRange');
    expect(validateEntryMethod({ ...invite, referralLimit: 2.5 }).referralLimit).toBe('inviteLimitRange');
    expect(validateEntryMethod(item({ entryType: 50, targetUrl: '' }))).toEqual({});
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

  it('forbids "Diária" for referral, newsletter, loyalty, the e-mail actions and Instagram 2/53/54/55 (OnceOnlyTypes)', () => {
    const onceOnly = ENTRY_ACTION_CATALOG.filter((action) => action.onceOnly).map((action) => action.type).sort((a, b) => a - b);
    expect(onceOnly).toEqual([2, 3, 4, 47, 50, 51, 53, 54, 55]);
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
      // Tag friends (55) has a plural CTA ("Comentar marcando {{count}} amigos").
      const cta = locale.entryActions[action.key]?.cta ?? locale.entryActions[action.key]?.cta_other;
      expect(cta, `${action.key}.cta`).toBeTruthy();
      // Instagram CTAs are the action text of the "O que fazer" block (components.md §39.1, e.g.
      // "Comentar marcando {{count}} amigos"), so their approved texts may go a bit longer.
      expect(cta!.length, `${action.key}.cta`).toBeLessThanOrEqual(action.kind === 'instagram' ? 45 : 30);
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

  it.each(LOCALES)('has the e-mail actions texts and refusal messages in %s (feature 010)', (language, locale) => {
    EMAIL_TYPES.forEach((type) => {
      const key = getEntryAction(type)!.key;
      expect(locale.entryActions[key]?.name, `${key}.name`).toBeTruthy();
      expect(locale.entryActions[key]?.defaultLabel, `${key}.defaultLabel`).toBeTruthy();
      expect(locale.entryActions[key]?.cta, `${key}.cta`).toBeTruthy();
    });
    EMAIL_ERROR_CODES.forEach((code) => {
      expect(locale.entryMethod.errors[code], `entryMethod.errors.${code}`).toBeTruthy();
    });
    // Final CTAs of the approved design (components.md §34.1, T041).
    const ctas: Record<string, [string, string]> = {
      pt: ['Confirmar e-mail', 'Convidar amigos'],
      en: ['Confirm email', 'Invite friends'],
      es: ['Confirmar correo', 'Invitar amigos'],
    };
    expect(locale.entryActions.confirmEmail.cta).toBe(ctas[language][0]);
    expect(locale.entryActions.emailInvite.cta).toBe(ctas[language][1]);
    expect(locale.entryMethod.errors.SEND_FAILED, 'entryMethod.errors.SEND_FAILED').toBeTruthy();
    expect(locale.entryMethod.errors.CONFIRMATION_RATE_LIMITED).toContain('{{time}}');
  });

  it('uses the platform color for brand tiles and the category token otherwise', () => {
    expect(entryActionTileStyle(getEntryAction(ENTRY_ACTION_TYPE.TIKTOK)!)).toEqual({
      background: 'var(--color-platform-tiktok)',
      color: 'var(--color-platform-tiktok-ink)',
    });
    // Feature 011 (entry-methods.md §12.1): never the Instagram brand color, the primary token instead.
    INSTAGRAM_ACTION_TYPES.forEach((type) => {
      expect(entryActionTileStyle(getEntryAction(type)!)).toEqual({
        background: 'var(--color-primary)',
        color: 'var(--color-primary-foreground)',
      });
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
