// T032 (US2, feature 008): local validation of the answer actions (data-model §3), mirror of the
// backend CampaignEntryValidator.
import { ENTRY_ACTION_TYPE } from '../Services/entryActionCatalog';
import { hasEntryMethodErrors, validateEntryMethod } from '../Services/entryMethodValidation';
import type { EntryMethodFormItem } from '../types/campaignEntry';

const item = (entryType: number, overrides: Partial<EntryMethodFormItem> = {}): EntryMethodFormItem => ({
  key: 'a',
  entryType,
  title: 'Tarefa',
  entries: 1,
  daily: false,
  mandatory: false,
  unlockAfterPoints: 0,
  targetUrl: '',
  entryLabel: '',
  entryValue: '',
  instructions: '',
  eventStartAt: '',
  eventEndAt: '',
  ...overrides,
});

const T = ENTRY_ACTION_TYPE;

describe('validateEntryMethod — answer actions', () => {
  it('6 custom: instruction required (≤ 500), optional link valid when given', () => {
    expect(validateEntryMethod(item(T.CREATE_YOUR_OWN)).instructions).toBe('instructionsRequired');
    expect(validateEntryMethod(item(T.CREATE_YOUR_OWN, { instructions: 'x'.repeat(501) })).instructions).toBe('instructionsTooLong');
    expect(validateEntryMethod(item(T.CREATE_YOUR_OWN, { instructions: 'Marque dois amigos', targetUrl: 'nope' })).targetUrl)
      .toBe('urlInvalid');
    expect(validateEntryMethod(item(T.CREATE_YOUR_OWN, { instructions: 'Marque dois amigos' }))).toEqual({});
    expect(validateEntryMethod(item(T.CREATE_YOUR_OWN, { instructions: 'Marque', targetUrl: 'https://instagram.com/p/1' }))).toEqual({});
  });

  it('7 question: question required (≤ 300)', () => {
    expect(validateEntryMethod(item(T.BONUS_FORM_FIELD, { entryLabel: '   ' })).entryLabel).toBe('questionRequired');
    expect(validateEntryMethod(item(T.BONUS_FORM_FIELD, { entryLabel: 'x'.repeat(301) })).entryLabel).toBe('questionTooLong');
    expect(validateEntryMethod(item(T.BONUS_FORM_FIELD, { entryLabel: 'Qual seu sabor favorito?' }))).toEqual({});
  });

  it('8 secret code: required, ≤ 100, no spaces at the ends; hint ≤ 500', () => {
    expect(validateEntryMethod(item(T.SECRET_CODE)).entryValue).toBe('codeRequired');
    expect(validateEntryMethod(item(T.SECRET_CODE, { entryValue: 'x'.repeat(101) })).entryValue).toBe('codeTooLong');
    expect(validateEntryMethod(item(T.SECRET_CODE, { entryValue: ' VIRALT2026' })).entryValue).toBe('codeSpaces');
    expect(validateEntryMethod(item(T.SECRET_CODE, { entryValue: 'VIRALT2026', instructions: 'x'.repeat(501) })).instructions)
      .toBe('instructionsTooLong');
    expect(validateEntryMethod(item(T.SECRET_CODE, { entryValue: 'VIRALT 2026' }))).toEqual({});
  });

  it('22 wallet: network optional (≤ 60)', () => {
    expect(validateEntryMethod(item(T.CRYPTO_WALLET))).toEqual({});
    expect(validateEntryMethod(item(T.CRYPTO_WALLET, { entryLabel: 'x'.repeat(61) })).entryLabel).toBe('networkTooLong');
  });

  it('49 calendar: title ≤ 300, end after start, and a date (event end or campaign end)', () => {
    const withEnd = { campaignEndTime: '2026-12-31T23:59' };
    const noEnd = { campaignEndTime: '' };
    expect(validateEntryMethod(item(T.ADD_TO_CALENDAR), withEnd)).toEqual({});
    expect(validateEntryMethod(item(T.ADD_TO_CALENDAR), noEnd).eventEndAt).toBe('eventDateRequired');
    expect(validateEntryMethod(item(T.ADD_TO_CALENDAR, { eventEndAt: '2026-12-20T21:00' }), noEnd)).toEqual({});
    expect(validateEntryMethod(item(T.ADD_TO_CALENDAR, {
      eventStartAt: '2026-12-20T21:00', eventEndAt: '2026-12-20T19:00',
    }), withEnd).eventEndAt).toBe('eventEndBeforeStart');
    expect(validateEntryMethod(item(T.ADD_TO_CALENDAR, { entryLabel: 'x'.repeat(301) }), withEnd).entryLabel).toBe('eventTitleTooLong');
    // Without the campaign context the "no date at all" rule is left to the API.
    expect(validateEntryMethod(item(T.ADD_TO_CALENDAR))).toEqual({});
  });

  it('hasEntryMethodErrors uses the campaign context', () => {
    const calendar = item(T.ADD_TO_CALENDAR);
    expect(hasEntryMethodErrors([calendar], { campaignEndTime: '' })).toBe(true);
    expect(hasEntryMethodErrors([calendar], { campaignEndTime: '2026-12-31T23:59' })).toBe(false);
  });
});
