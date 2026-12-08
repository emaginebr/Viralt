// T017 / T023 / T027 (feature 011): Instagram actions — catalog, the helper mirror of
// `InstagramUrl` (R4), the builder validation per type, the form round trip, the summary, the
// public visibility and the participant GraphQL query.
import {
  ENTRY_ACTION_CATALOG, ENTRY_ACTION_TYPE, INSTAGRAM_TYPES, LINK_TYPES, groupByCategory, getEntryAction,
  hasExtraField, isModeratedEntryAction, isOnceOnlyEntryAction,
} from '../Services/entryActionCatalog';
import {
  areValidHashtags, firstInvalidHashtag, formatHashtagsInput, instagramPostError, instagramProfileError,
  normalizeInstagramHandle, normalizeInstagramPost, normalizeInstagramProfile,
} from '../Services/instagram';
import { validateEntryMethod } from '../Services/entryMethodValidation';
import { isEntryShownToParticipant } from '../Services/entryMethodState';
import { toEntryFormItem, toEntryPayload } from '../Pages/CampaignBuilderPage/formState';
import { instagramSummaryExtra } from '../Pages/CampaignBuilderPage/steps/entrySummary';
import { publicService } from '../Services/publicService';
import type { EntryMethod, EntryMethodFormItem } from '../types/campaignEntry';

const T = ENTRY_ACTION_TYPE;

const formItem = (entryType: number, overrides: Partial<EntryMethodFormItem> = {}): EntryMethodFormItem => ({
  key: 'ig',
  entryType,
  title: 'Tarefa',
  entries: 2,
  daily: false,
  mandatory: false,
  unlockAfterPoints: 0,
  targetUrl: '',
  entryLabel: '',
  instructions: '',
  minMentions: entryType === T.INSTAGRAM_TAG_FRIENDS ? 2 : null,
  ...overrides,
});

/** `t` of the tests: the key, plus the params (`key(name=value)`). */
const t = ((key: string, options?: Record<string, unknown>) => {
  const parts = Object.entries(options ?? {}).map(([name, value]) => `${name}=${String(value)}`);
  return parts.length ? `${key}(${parts.join(',')})` : key;
}) as unknown as Parameters<typeof instagramSummaryExtra>[1];

describe('catalog (T007)', () => {
  it('has the 7 Instagram actions in the first category, available, with kind "instagram"', () => {
    const groups = groupByCategory();
    expect(groups[0].category).toBe('instagram');
    expect(groups[0].actions.map((action) => action.type)).toEqual([2, 52, 53, 54, 55, 56, 57]);
    expect([...INSTAGRAM_TYPES].sort((a, b) => a - b)).toEqual([2, 52, 53, 54, 55, 56, 57]);
    groups[0].actions.forEach((action) => {
      expect(action.available).toBe(true);
      expect(action.kind).toBe('instagram');
      expect(action.moderated).toBe(false);
    });
    expect(LINK_TYPES.has(2)).toBe(false);
    expect(LINK_TYPES.size).toBe(35);
    expect(ENTRY_ACTION_CATALOG.filter((action) => action.category === 'social').some((action) => action.type === 2)).toBe(false);
  });

  it('takes onceOnly from the type: 2, 53, 54, 55 once; 52, 56, 57 may be daily', () => {
    [2, 53, 54, 55].forEach((type) => expect(isOnceOnlyEntryAction(type)).toBe(true));
    [52, 56, 57].forEach((type) => expect(isOnceOnlyEntryAction(type)).toBe(false));
  });

  it('maps the own fields per type (profile/post in targetUrl, keyword/hashtags in entryLabel)', () => {
    expect(getEntryAction(2)?.extraFields).toEqual(['profile']);
    expect(getEntryAction(52)?.extraFields).toEqual(['profile']);
    expect(getEntryAction(53)?.extraFields).toEqual(['post']);
    expect(getEntryAction(54)?.extraFields).toEqual(['post', 'keyword']);
    expect(getEntryAction(55)?.extraFields).toEqual(['post', 'minMentions']);
    expect(getEntryAction(56)?.extraFields).toEqual(['post']);
    expect(getEntryAction(57)?.extraFields).toEqual(['hashtags', 'profile', 'instructions']);
    expect(hasExtraField(53, 'targetUrl')).toBe(true);
    expect(hasExtraField(54, 'entryLabel')).toBe(true);
    expect(hasExtraField(53, 'entryLabel')).toBe(false);
    expect(hasExtraField(57, 'entryLabel')).toBe(true);
    expect(hasExtraField(57, 'instructions')).toBe(true);
    expect(hasExtraField(2, 'instructions')).toBe(false);
  });

  it('no Instagram action is moderated (all of them, 57 included, complete with "Já fiz")', () => {
    [...INSTAGRAM_TYPES].forEach((type) => expect(isModeratedEntryAction(type)).toBe(false));
    expect(isModeratedEntryAction(T.UPLOAD_FILE)).toBe(true);
    expect(isModeratedEntryAction(T.MANUAL_PURCHASE)).toBe(true);
  });
});

describe('Services/instagram (R4 mirror)', () => {
  it('normalizes the profile from @Marca, marca and links (querystring dropped)', () => {
    expect(normalizeInstagramProfile('@Marca')).toBe('https://www.instagram.com/marca/');
    expect(normalizeInstagramProfile('marca')).toBe('https://www.instagram.com/marca/');
    expect(normalizeInstagramProfile('https://instagram.com/marca/?hl=pt')).toBe('https://www.instagram.com/marca/');
    expect(normalizeInstagramProfile('m.instagram.com/su.marca')).toBe('https://www.instagram.com/su.marca/');
    expect(normalizeInstagramHandle('@Ana')).toBe('ana');
  });

  it('refuses invalid usernames, reserved paths and other hosts', () => {
    expect(normalizeInstagramHandle('.ana')).toBeNull();
    expect(normalizeInstagramHandle('ana.')).toBeNull();
    expect(normalizeInstagramHandle('a..na')).toBeNull();
    expect(normalizeInstagramHandle('a'.repeat(31))).toBeNull();
    expect(normalizeInstagramHandle('ana souza')).toBeNull();
    expect(normalizeInstagramHandle('https://instagram.com/explore/')).toBeNull();
    expect(normalizeInstagramHandle('https://facebook.com/marca')).toBeNull();
  });

  it('normalizes posts and reels (also /usuario/p/id), keeping the id case', () => {
    expect(normalizeInstagramPost('https://www.instagram.com/p/C1a2B3c4D5e/?igsh=xyz')?.url)
      .toBe('https://www.instagram.com/p/C1a2B3c4D5e/');
    expect(normalizeInstagramPost('instagram.com/reel/AbCdE12/')).toMatchObject({ kind: 'reel', id: 'AbCdE12' });
    expect(normalizeInstagramPost('https://instagram.com/marca/p/C1a2B3c4D5e')?.url)
      .toBe('https://www.instagram.com/p/C1a2B3c4D5e/');
    expect(normalizeInstagramPost('https://instagram.com/p/abc')).toBeNull();
    expect(normalizeInstagramPost('https://instagram.com/marca')).toBeNull();
  });

  it('classifies the builder errors of the profile and the post fields', () => {
    expect(instagramProfileError('')).toBe('igProfileRequired');
    expect(instagramProfileError('ana..b')).toBe('igProfileInvalid');
    expect(instagramProfileError('https://www.instagram.com/p/C1a2B3c4D5e/')).toBe('igProfileIsPost');
    expect(instagramProfileError('https://tiktok.com/@marca')).toBe('igProfileOtherSite');
    expect(instagramProfileError('@marca')).toBeNull();
    expect(instagramPostError('')).toBe('igPostRequired');
    expect(instagramPostError('https://www.instagram.com/marca/')).toBe('igPostIsProfile');
    expect(instagramPostError('@marca')).toBe('igPostIsProfile');
    expect(instagramPostError('https://youtube.com/watch?v=1')).toBe('igPostOtherSite');
    expect(instagramPostError('https://www.instagram.com/p/x/')).toBe('igPostInvalid');
    expect(instagramPostError('https://www.instagram.com/reel/C1a2B3c4D5e/')).toBeNull();
  });

  it('formats and validates the hashtags', () => {
    expect(formatHashtagsInput('suamarca  promo')).toBe('#suamarca #promo');
    expect(areValidHashtags('#marca #promo_2026 #verão')).toBe(true);
    expect(areValidHashtags('#marca #pro-mo')).toBe(false);
    expect(firstInvalidHashtag('#ok #pro-mo')).toBe('#pro-mo');
    expect(areValidHashtags(`#${'a'.repeat(100)}`)).toBe(false);
  });
});

describe('builder validation per type (T015)', () => {
  it('requires a valid profile on 2 and 52 and a post on 53–56', () => {
    expect(validateEntryMethod(formItem(2)).targetUrl).toBe('igProfileRequired');
    expect(validateEntryMethod(formItem(52, { targetUrl: 'https://www.instagram.com/p/C1a2B3c4D5e/' })).targetUrl).toBe('igProfileIsPost');
    expect(validateEntryMethod(formItem(2, { targetUrl: '@marca' }))).toEqual({});
    [53, 54, 55, 56].forEach((type) => {
      expect(validateEntryMethod(formItem(type)).targetUrl).toBe('igPostRequired');
      expect(validateEntryMethod(formItem(type, { targetUrl: 'https://www.instagram.com/p/C1a2B3c4D5e/' }))).toEqual({});
    });
  });

  it('keyword (54) up to 100; minimum of friends (55) from 1 to 5', () => {
    const post = 'https://www.instagram.com/p/C1a2B3c4D5e/';
    expect(validateEntryMethod(formItem(54, { targetUrl: post, entryLabel: 'x'.repeat(101) })).entryLabel).toBe('igKeywordTooLong');
    expect(validateEntryMethod(formItem(55, { targetUrl: post, minMentions: 6 })).minMentions).toBe('igMinMentionsRange');
    expect(validateEntryMethod(formItem(55, { targetUrl: post, minMentions: 5 }))).toEqual({});
  });

  it('publish post (57): hashtags and/or a profile, at least one', () => {
    expect(validateEntryMethod(formItem(57)).entryLabel).toBe('igPublishRequirement');
    expect(validateEntryMethod(formItem(57, { entryLabel: '#marca' }))).toEqual({});
    expect(validateEntryMethod(formItem(57, { targetUrl: '@marca' }))).toEqual({});
    expect(validateEntryMethod(formItem(57, { entryLabel: '#pro-mo' })).entryLabel).toBe('igHashtagInvalid');
    expect(validateEntryMethod(formItem(57, { targetUrl: 'https://x.com/marca' })).targetUrl).toBe('igProfileOtherSite');
  });
});

describe('form round trip (T015)', () => {
  const saved = (overrides: Partial<EntryMethod>): EntryMethod => ({
    entryId: 9, campaignId: 3, entryType: 2, title: 'Siga', entries: 3, daily: true, mandatory: false,
    unlockAfterPoints: 0, sortOrder: 0, targetUrl: 'https://www.instagram.com/marca/', icon: null, ...overrides,
  });

  it('shows the saved profile as @marca, never daily on 2, and sends the normalized URL back', () => {
    const item = toEntryFormItem(saved({ stats: { approved: 3, pending: 0, rejected: 0 } }), null);
    expect(item).toMatchObject({ targetUrl: '@marca', daily: false, minMentions: null });
    expect(item.stats).toEqual({ approved: 3, pending: 0, rejected: 0 });
    const payload = toEntryPayload(item, 3, 0, '');
    expect(payload).toMatchObject({
      targetUrl: 'https://www.instagram.com/marca/', daily: false, minMentions: null,
      entryLabel: null, instructions: null,
    });
  });

  it('keeps a legacy target that is not an Instagram profile as typed', () => {
    expect(toEntryFormItem(saved({ targetUrl: 'https://example.com/x' }), null).targetUrl).toBe('https://example.com/x');
  });

  it('tag friends: default 2 friends; posts normalized; 52 daily; 57 hashtags normalized', () => {
    const tag = toEntryFormItem(saved({ entryType: 55, targetUrl: 'https://www.instagram.com/p/C1a2B3c4D5e/', minMentions: null }), null);
    expect(tag.minMentions).toBe(2);
    expect(toEntryPayload({ ...tag, targetUrl: 'instagram.com/p/C1a2B3c4D5e?igsh=1' }, 3, 0, ''))
      .toMatchObject({ targetUrl: 'https://www.instagram.com/p/C1a2B3c4D5e/', minMentions: 2, daily: false });
    expect(toEntryPayload(formItem(52, { targetUrl: '@marca', daily: true }), 3, 0, ''))
      .toMatchObject({ daily: true, minMentions: null });
    expect(toEntryPayload(formItem(57, { entryLabel: '  #marca   #promo ' }), 3, 0, ''))
      .toMatchObject({ entryLabel: '#marca #promo', targetUrl: null });
  });

  it('never sends requireVerification (no Instagram type asks for it, 57 included)', () => {
    [2, 52, 53, 54, 55, 56, 57].forEach((type) => {
      const payload = toEntryPayload(formItem(type, { targetUrl: '@marca', entryLabel: '#marca' }), 3, 0, '');
      expect(payload).not.toHaveProperty('requireVerification');
    });
  });

  it('the other types send minMentions null', () => {
    const visit = formItem(T.VISIT_PAGE, { targetUrl: 'https://example.com', minMentions: 3 });
    expect(toEntryPayload(visit, 3, 0, '')).toMatchObject({ minMentions: null });
  });
});

describe('collapsed summary (§12.7)', () => {
  it('target · extra', () => {
    expect(instagramSummaryExtra(formItem(2, { targetUrl: '@marca' }), t)?.text).toBe('@marca');
    expect(instagramSummaryExtra(formItem(55, { targetUrl: 'https://www.instagram.com/p/C1a2B3c4D5e/' }), t)?.text)
      .toBe('campaignBuilder.entries.summaryIgPost · campaignBuilder.entries.summaryIgFriends(count=2)');
    expect(instagramSummaryExtra(formItem(54, { targetUrl: 'https://www.instagram.com/p/C1a2B3c4D5e/', entryLabel: 'eu quero' }), t)?.text)
      .toContain('“eu quero”');
    expect(instagramSummaryExtra(formItem(57, { entryLabel: '#marca', targetUrl: '@loja' }), t)?.text).toBe('#marca · @loja');
  });

  it('flags the missing datum', () => {
    expect(instagramSummaryExtra(formItem(2), t)).toEqual({ text: 'campaignBuilder.entries.summaryIgProfileMissing', missing: true });
    expect(instagramSummaryExtra(formItem(53), t)).toEqual({ text: 'campaignBuilder.entries.summaryIgPostMissing', missing: true });
    expect(instagramSummaryExtra(formItem(57), t)).toEqual({ text: 'campaignBuilder.entries.summaryIgPublishMissing', missing: true });
  });
});

describe('participant side (T016)', () => {
  it('hides a profile/post task without target; 57 is shown without it', () => {
    expect(isEntryShownToParticipant({ entryType: 2, url: null })).toBe(false);
    expect(isEntryShownToParticipant({ entryType: 53, url: 'https://www.instagram.com/p/C1a2B3c4D5e/' })).toBe(true);
    expect(isEntryShownToParticipant({ entryType: 57, url: null })).toBe(true);
  });
});

describe('publicService (T027)', () => {
  let fetchMock: ReturnType<typeof vi.fn>;
  const json = (payload: unknown): Response => ({
    ok: true, status: 200, headers: new Headers({ 'Content-Type': 'application/json' }),
    json: async () => payload, text: async () => JSON.stringify(payload),
  }) as unknown as Response;

  beforeEach(() => {
    fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it('myParticipant asks only emailVerified (no Instagram @)', async () => {
    fetchMock.mockResolvedValue(json({ data: { myParticipant: { emailVerified: true } } }));

    await expect(publicService.getMyParticipant('tok')).resolves.toEqual({ emailVerified: true });
    const body = JSON.parse((fetchMock.mock.calls[0] as [string, RequestInit])[1].body as string) as { query: string };
    expect(body.query).not.toMatch(/instagramHandle/);
  });

  it('the campaign tasks query does not ask requireVerification', async () => {
    fetchMock.mockResolvedValue(json({ data: { campaignBySlug: null } }));

    await publicService.getCampaignDetails('demo').catch((): null => null);
    const body = JSON.parse((fetchMock.mock.calls[0] as [string, RequestInit])[1].body as string) as { query: string };
    expect(body.query).not.toMatch(/requireVerification/);
  });
});
