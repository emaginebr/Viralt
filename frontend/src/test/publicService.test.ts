// publicService.getCampaign: anonymous query against the public `campaign(slug)` field.
// T031: the `?ref=` link uses the public referral code (`referralLink`), never the secret token.
// T010 (feature 010): the participant sign-up sends the active i18next language.
import { createElement, type PropsWithChildren } from 'react';
import { act, render, renderHook, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { publicService, toLocalClientEntry, toParticipantLanguage } from '../Services/publicService';
import { PublicCampaignProvider } from '../Contexts/PublicCampaignContext';
import usePublicCampaign from '../hooks/usePublicCampaign';
import {
  ApiError, buildReferralLink, clearParticipantToken, loadParticipantReferralCode, loadParticipantToken,
  saveParticipantToken,
} from '../Services/apiHelpers';
import CampaignJoinForm from '../Components/CampaignJoinForm';
import type { CampaignInfo } from '../types/campaign';

/** Active i18next language of the mock (the context reads `resolvedLanguage`). */
const i18nState = vi.hoisted(() => ({ language: 'pt' }));

// react-i18next: t() returns the key (the form only needs labels).
vi.mock('react-i18next', () => ({
  useTranslation: () => ({
    t: (key: string): string => key,
    i18n: { language: i18nState.language, resolvedLanguage: i18nState.language, changeLanguage: () => Promise.resolve() },
    ready: true,
  }),
}));

interface GraphQLBody {
  query: string;
  variables: Record<string, unknown>;
}

const jsonResponse = (payload: unknown): Response =>
  ({
    ok: true,
    status: 200,
    statusText: 'OK',
    headers: new Headers({ 'Content-Type': 'application/json' }),
    json: async () => payload,
    text: async () => JSON.stringify(payload),
  }) as unknown as Response;

const campaignNode = (campaignId: number, slug: string) => ({
  campaignId,
  title: `Campaign ${campaignId}`,
  description: '',
  slug,
  status: 2,
  isPublished: true,
  totalParticipants: 0,
  prizes: [
    { prizeId: 2, campaignId, title: 'Second', sortOrder: 2, quantity: 1 },
    { prizeId: 1, campaignId, title: 'First', sortOrder: 1, quantity: 1 },
  ],
  campaignEntries: [
    { entryId: 20, campaignId, title: 'Share', entries: 3, sortOrder: 5, entryType: 1, icon: null, instructions: null, entryLabel: null, targetUrl: null },
    { entryId: 10, campaignId, title: 'Follow', entries: 1, sortOrder: 1, entryType: 2, icon: 'instagram', instructions: 'Follow us', entryLabel: null as string | null, targetUrl: 'https://example.com' },
    { entryId: 30, campaignId, title: 'Bonus', entries: 5, sortOrder: 9, entryType: 1, icon: 'visit-page', instructions: null as string | null, entryLabel: null as string | null, targetUrl: 'https://bonus.example', daily: true, mandatory: false, unlockAfterPoints: 4 },
  ],
});

describe('publicService.getCampaign', () => {
  let fetchMock: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  const lastBody = (): GraphQLBody => {
    const [, init] = fetchMock.mock.calls[fetchMock.mock.calls.length - 1] as [string, RequestInit];
    return JSON.parse(init.body as string) as GraphQLBody;
  };

  it('queries the public campaign(slug) field without hidden fields or auth', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ data: { campaign: [] } }));

    await publicService.getCampaign('my-slug');

    expect(fetchMock).toHaveBeenCalledTimes(1);
    const [url, init] = fetchMock.mock.calls[0] as [string, RequestInit];
    expect(url).toMatch(/\/graphql$/);
    expect((init.headers as Record<string, string>).Authorization).toBeUndefined();

    const body = lastBody();
    expect(body.variables).toEqual({ slug: 'my-slug' });
    expect(body.query).toMatch(/\bcampaign\(/);
    expect(body.query).not.toMatch(/campaignBySlug/);
    expect(body.query).not.toMatch(/\buserId\b/);
    expect(body.query).not.toMatch(/\bpassword\b/);
    expect(body.query).not.toMatch(/\bgeoCountries\b/);
    expect(body.query).not.toMatch(/\bcouponCode\b/);
  });

  it('asks unlockAfterPoints (and the other rule fields) of campaignEntries, never the hidden ones', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ data: { campaign: [] } }));

    await publicService.getCampaignDetails('my-slug');

    const entriesBlock = /campaignEntries\s*\{([^}]*)\}/.exec(lastBody().query)?.[1] ?? '';
    for (const field of ['entryId', 'entryType', 'title', 'entries', 'daily', 'mandatory', 'unlockAfterPoints', 'sortOrder', 'targetUrl', 'icon', 'instructions']) {
      expect(entriesBlock).toMatch(new RegExp(`\\b${field}\\b`));
    }
    for (const field of ['externalEntryId', 'externalProvider', 'entryValue', 'clientEntries', 'campaignEntryOptions']) {
      expect(entriesBlock).not.toMatch(new RegExp(`\\b${field}\\b`));
    }
  });

  it('returns the first item of the list', async () => {
    fetchMock.mockResolvedValue(
      jsonResponse({ data: { campaign: [campaignNode(7, 'first'), campaignNode(8, 'second')] } }),
    );

    const campaign = await publicService.getCampaign('first');

    expect(campaign).not.toBeNull();
    expect(campaign.campaignId).toBe(7);
    expect(campaign.slug).toBe('first');
    expect(campaign).not.toHaveProperty('prizes');
    expect(campaign).not.toHaveProperty('campaignEntries');
  });

  it('returns null when the list is empty', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ data: { campaign: [] } }));

    await expect(publicService.getCampaign('missing')).resolves.toBeNull();
  });

  it('returns prizes and entry actions sorted by sortOrder (getCampaignDetails)', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ data: { campaign: [campaignNode(7, 'first')] } }));

    const details = await publicService.getCampaignDetails('first');

    expect(details.prizes.map((p) => p.prizeId)).toEqual([1, 2]);
    expect(details.prizes.every((p) => p.couponCode === null)).toBe(true);
    expect(details.entryMethods.map((e) => e.entryMethodId)).toEqual([10, 20, 30]);
    expect(details.entryMethods[2]).toMatchObject({
      entryMethodId: 30,
      points: 5,
      daily: true,
      mandatory: false,
      unlockAfterPoints: 4,
      sortOrder: 9,
    });
    expect(details.entryMethods[0]).toEqual({
      entryMethodId: 10,
      title: 'Follow',
      description: 'Follow us',
      points: 1,
      entryType: 2,
      icon: 'instagram',
      url: 'https://example.com',
      daily: false,
      mandatory: false,
      unlockAfterPoints: 0,
      sortOrder: 1,
      entryLabel: null,
      instructions: 'Follow us',
      eventStartAt: null,
      eventEndAt: null,
      // Feature 009 fields (absent in the node → null).
      referralLimit: null,
      minPreviousCampaigns: null,
      survey: null,
      // Feature 011 field (absent in the node → null).
      minMentions: null,
    });
  });

  it('asks and reads the Instagram fields (feature 011)', async () => {
    const base = campaignNode(7, 'first');
    const tagFriends = {
      entryId: 55, campaignId: 7, title: 'Marque 2 amigos', entries: 3, sortOrder: 11, entryType: 55, icon: null as string | null,
      instructions: null as string | null, entryLabel: null as string | null,
      targetUrl: 'https://www.instagram.com/p/C1a2B3c4D5e/', minMentions: 2,
    };
    fetchMock.mockResolvedValue(jsonResponse({ data: { campaign: [{ ...base, campaignEntries: [tagFriends] }] } }));

    const details = await publicService.getCampaignDetails('first');

    const entriesBlock = /campaignEntries\s*\{([^}]*)\}/.exec(lastBody().query)?.[1] ?? '';
    expect(entriesBlock).toMatch(/\bminMentions\b/);
    expect(entriesBlock).not.toMatch(/\brequireVerification\b/);
    expect(details.entryMethods[0]).toMatchObject({ entryType: 55, minMentions: 2 });
    expect(details.entryMethods[0]).not.toHaveProperty('requireVerification');
  });

  it('reads the answer-action fields (feature 008) and never asks the secret code', async () => {
    const base = campaignNode(7, 'first');
    const calendarEntry = {
      entryId: 40, campaignId: 7, title: 'Agenda', entries: 2, sortOrder: 10, entryType: 49, icon: null as string | null,
      instructions: null as string | null, entryLabel: 'Live de lançamento', targetUrl: null as string | null,
      eventStartAt: '2026-12-20T22:00:00', eventEndAt: '2026-12-21T00:00:00',
    };
    const node = { ...base, campaignEntries: [...base.campaignEntries, calendarEntry] };
    fetchMock.mockResolvedValue(jsonResponse({ data: { campaign: [node] } }));

    const details = await publicService.getCampaignDetails('first');

    const entriesBlock = /campaignEntries\s*\{([^}]*)\}/.exec(lastBody().query)?.[1] ?? '';
    for (const field of ['entryLabel', 'instructions', 'eventStartAt', 'eventEndAt']) {
      expect(entriesBlock).toMatch(new RegExp(`\\b${field}\\b`));
    }
    expect(entriesBlock).not.toMatch(/\bentryValue\b/);
    expect(details?.entryMethods.find((e) => e.entryMethodId === 40)).toMatchObject({
      entryType: 49,
      entryLabel: 'Live de lançamento',
      eventStartAt: '2026-12-20T22:00:00',
      eventEndAt: '2026-12-21T00:00:00',
    });
  });
});

// Feature 012 (T028): winners of an ended campaign, public-safe fields only.
describe('publicService.getWinners', () => {
  let fetchMock: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it('queries winners(slug) anonymously, without private fields, and maps name and prize', async () => {
    fetchMock.mockResolvedValue(jsonResponse({
      data: {
        winners: [
          { winnerId: 2, clientId: 11, prizeId: 5, selectedAt: '2026-12-01T10:00:00', client: { name: 'Ana' }, prize: { title: 'Fone' } },
          { winnerId: 1, clientId: 12, prizeId: null, selectedAt: null, client: null, prize: null },
        ],
      },
    }));

    const winners = await publicService.getWinners('layout12');

    const [url, init] = fetchMock.mock.calls[0] as [string, RequestInit];
    expect(url).toMatch(/\/graphql$/);
    expect((init.headers as Record<string, string>).Authorization).toBeUndefined();
    const body = JSON.parse(init.body as string) as GraphQLBody;
    expect(body.variables).toEqual({ slug: 'layout12' });
    expect(body.query).toMatch(/\bwinners\(slug: \$slug\)/);
    expect(body.query).not.toMatch(/\b(email|phone|token|claimData|ipAddress|couponCode)\b/i);

    expect(winners).toEqual([
      { winnerId: 2, clientId: 11, name: 'Ana', prizeId: 5, prizeTitle: 'Fone', selectedAt: '2026-12-01T10:00:00' },
      { winnerId: 1, clientId: 12, name: '', prizeId: null, prizeTitle: null, selectedAt: null },
    ]);
  });

  it('returns an empty list when the campaign has no winners', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ data: { winners: null } }));
    await expect(publicService.getWinners('layout12')).resolves.toEqual([]);
  });
});

describe('publicService REST (PublicController)', () => {
  let fetchMock: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  const lastCall = (): { url: string; init: RequestInit; body: Record<string, unknown> } => {
    const [url, init] = fetchMock.mock.calls[fetchMock.mock.calls.length - 1] as [string, RequestInit];
    return { url, init, body: JSON.parse(init.body as string) as Record<string, unknown> };
  };

  it('register sends RegisterRequest (campaignSlug, no campaignId) and returns the token and the public code', async () => {
    fetchMock.mockResolvedValue(
      jsonResponse({ sucesso: true, token: 'tok-123', referralLink: 'REF1', totalEntries: 0 }),
    );

    const result = await publicService.register({
      campaignSlug: 'summer',
      name: 'Ana',
      email: 'ana@example.com',
      phone: '',
      birthday: null,
      // The friend's public referral code, as read from ?ref=
      referralToken: 'FRIENDCODE',
    });

    const { url, init, body } = lastCall();
    expect(url).toMatch(/\/api\/Public\/register$/);
    expect(init.method).toBe('POST');
    expect(body).toEqual({
      campaignSlug: 'summer',
      name: 'Ana',
      email: 'ana@example.com',
      phone: '',
      birthday: null,
      referralToken: 'FRIENDCODE',
    });
    expect(body).not.toHaveProperty('campaignId');
    expect(result.sucesso).toBe(true);
    expect(result.token).toBe('tok-123');
    expect(result.referralLink).toBe('REF1');
    expect(result.totalEntries).toBe(0);
  });

  it('register sends the participant language when given (feature 010)', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ sucesso: true, token: 'tok-1', referralLink: 'R', totalEntries: 0 }));

    await publicService.register({
      campaignSlug: 'summer', name: 'Ana', email: 'ana@example.com', phone: '', birthday: null, referralToken: null,
      language: 'es',
    });

    expect(lastCall().body).toMatchObject({ campaignSlug: 'summer', language: 'es' });
  });

  it('toParticipantLanguage maps i18next codes to pt/en/es, anything else to pt', () => {
    expect(toParticipantLanguage('pt-BR')).toBe('pt');
    expect(toParticipantLanguage('en-US')).toBe('en');
    expect(toParticipantLanguage('es')).toBe('es');
    expect(toParticipantLanguage('ES_ar')).toBe('es');
    expect(toParticipantLanguage('fr')).toBe('pt');
    expect(toParticipantLanguage('')).toBe('pt');
    expect(toParticipantLanguage(null)).toBe('pt');
    expect(toParticipantLanguage(undefined)).toBe('pt');
  });

  describe('PublicCampaignContext.register sends the active i18next language (feature 010)', () => {
    const wrapper = ({ children }: PropsWithChildren) => createElement(PublicCampaignProvider, null, children);

    afterEach(() => {
      i18nState.language = 'pt';
      clearParticipantToken('summer');
    });

    it.each([['pt', 'pt'], ['en', 'en'], ['es', 'es']])('active %s → language %s', async (active, expected) => {
      i18nState.language = active;
      fetchMock.mockResolvedValue(jsonResponse({ sucesso: true, token: 'tok-ctx', referralLink: 'R', totalEntries: 0 }));
      const { result } = renderHook(() => usePublicCampaign(), { wrapper });

      await act(async () => {
        await result.current.register({
          campaignSlug: 'summer', name: 'Ana', email: 'ana@example.com', phone: '', birthday: null, referralToken: null,
        });
      });

      expect(lastCall().url).toMatch(/\/api\/Public\/register$/);
      expect(lastCall().body.language).toBe(expected);
    });
  });

  it('register surfaces { sucesso: false, mensagem }', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ sucesso: false, mensagem: 'Campaign is not active' }));

    const result = await publicService.register({
      campaignSlug: 'closed', name: 'Ana', email: 'ana@example.com', phone: '', birthday: null, referralToken: null,
    });

    expect(result.sucesso).toBe(false);
    expect(result.mensagem).toBe('Campaign is not active');
    expect(result.token).toBeUndefined();
  });

  it('completeEntry sends CompleteEntryRequest (token, entryId, entryValue) and reads entriesEarned/totalEntries', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ sucesso: true, entriesEarned: 3, totalEntries: 7 }));

    const result = await publicService.completeEntry({ token: 'tok-123', entryId: 42, entryValue: null });

    const { url, init, body } = lastCall();
    expect(url).toMatch(/\/api\/Public\/complete-entry$/);
    expect(init.method).toBe('POST');
    expect(body).toEqual({ token: 'tok-123', entryId: 42, entryValue: null });
    expect(body).not.toHaveProperty('clientToken');
    expect(body).not.toHaveProperty('entryMethodId');
    expect(result).toEqual({ sucesso: true, entriesEarned: 3, totalEntries: 7 });
  });

  it('completeEntry exposes completedAt on success', async () => {
    fetchMock.mockResolvedValue(
      jsonResponse({ sucesso: true, entriesEarned: 3, totalEntries: 8, completedAt: '2026-12-01T14:03:00' }),
    );

    const result = await publicService.completeEntry({ token: 'tok-123', entryId: 45, entryValue: null });

    expect(result.completedAt).toBe('2026-12-01T14:03:00');
  });

  it('completeEntry exposes the refusal code and pointsMissing (HTTP 200, sucesso: false)', async () => {
    fetchMock.mockResolvedValue(
      jsonResponse({ sucesso: false, mensagem: 'Tarefa bloqueada', code: 'locked', pointsMissing: 2 }),
    );

    const result = await publicService.completeEntry({ token: 'tok-123', entryId: 45, entryValue: null });

    expect(result.sucesso).toBe(false);
    expect(result.code).toBe('locked');
    expect(result.pointsMissing).toBe(2);
  });

  it('completeEntry throws an ApiError with status 429 on the rate limit `entry`', async () => {
    fetchMock.mockResolvedValue({
      ok: false,
      status: 429,
      statusText: 'Too Many Requests',
      headers: new Headers(),
      json: async () => ({}),
      text: async () => '',
    } as unknown as Response);

    const error = await publicService.completeEntry({ token: 'tok-123', entryId: 45, entryValue: null })
      .catch((err: unknown) => err);

    expect(error).toBeInstanceOf(ApiError);
    expect((error as ApiError).status).toBe(429);
  });

  it('getMyEntries keeps every completion row (several per daily action) with completedAt', async () => {
    fetchMock.mockResolvedValue(jsonResponse({
      data: {
        myEntries: [
          { clientEntryId: 1, clientId: 9, entryId: 45, status: 1, entryValue: null, completedAt: '2026-11-29T15:00:00', entriesEarned: 1, entry: { campaignId: 7 } },
          { clientEntryId: 2, clientId: 9, entryId: 45, status: 1, entryValue: null, completedAt: '2026-11-30T15:00:00', entriesEarned: 1, entry: { campaignId: 7 } },
          { clientEntryId: 3, clientId: 9, entryId: 46, status: 1, entryValue: null, completedAt: '2026-11-30T16:00:00', entriesEarned: 2, entry: null },
        ],
      },
    }));

    const entries = await publicService.getMyEntries('tok-123');

    const [, init] = fetchMock.mock.calls[0] as [string, RequestInit];
    const body = JSON.parse(init.body as string) as GraphQLBody;
    expect(body.query).toMatch(/\bmyEntries\(token: \$token\)/);
    expect(body.query).toMatch(/\bcompletedAt\b/);
    expect(body.variables).toEqual({ token: 'tok-123' });

    expect(entries).toHaveLength(3);
    expect(entries.filter((e) => e.entryMethodId === 45).map((e) => e.completedAt))
      .toEqual(['2026-11-29T15:00:00', '2026-11-30T15:00:00']);
    expect(entries[2]).toMatchObject({ clientEntryId: 3, entryMethodId: 46, points: 2, completedAt: '2026-11-30T16:00:00' });
  });

  it('toLocalClientEntry uses the completedAt returned by the API, or now in UTC without Z', () => {
    expect(toLocalClientEntry(45, 3, '2026-12-01T14:03:00').completedAt).toBe('2026-12-01T14:03:00');
    const local = toLocalClientEntry(45, 3);
    expect(local.completedAt).toMatch(/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(\.\d+)?$/);
    expect(local.points).toBe(3);
  });

  it('trackView sends TrackViewRequest (campaignSlug, referrer)', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ sucesso: true, mensagem: 'View tracked' }));

    await publicService.trackView({ campaignSlug: 'summer', referrer: null });

    const { url, body } = lastCall();
    expect(url).toMatch(/\/api\/Public\/track-view$/);
    expect(body).toEqual({ campaignSlug: 'summer', referrer: null });
  });
});

describe('referral link (T031, contracts/referral.md)', () => {
  beforeEach(() => {
    localStorage.clear();
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it('keeps the public referral code next to the secret token, so the link survives a reload', () => {
    saveParticipantToken('summer', 'secret-tok', 'PUBLIC1');

    expect(loadParticipantToken('summer')).toBe('secret-tok');
    expect(loadParticipantReferralCode('summer')).toBe('PUBLIC1');
    expect(loadParticipantReferralCode('other')).toBeNull();

    clearParticipantToken('summer');
    expect(loadParticipantToken('summer')).toBeNull();
    expect(loadParticipantReferralCode('summer')).toBeNull();
  });

  it('a participant saved without a public code has no referral code (no link is built from the token)', () => {
    saveParticipantToken('summer', 'secret-tok');

    expect(loadParticipantToken('summer')).toBe('secret-tok');
    expect(loadParticipantReferralCode('summer')).toBeNull();
  });

  it('buildReferralLink puts the public code in ?ref=', () => {
    expect(buildReferralLink('https://viralt.example', 'summer', 'PUBLIC1'))
      .toBe('https://viralt.example/c/summer?ref=PUBLIC1');
  });

  it('CampaignJoinForm sends the ?ref= code and hands back the token and the public referralLink', async () => {
    const fetchMock = vi.fn().mockResolvedValue(
      jsonResponse({ sucesso: true, token: 'secret-tok', referralLink: 'PUBLIC1', totalEntries: 0 }),
    );
    vi.stubGlobal('fetch', fetchMock);
    const onRegistered = vi.fn();
    const campaign = {
      campaignId: 1,
      slug: 'summer',
      title: 'Summer',
      nameRequired: false,
      emailRequired: true,
      phoneRequired: false,
      termsUrl: null as string | null,
    } as CampaignInfo;

    render(createElement(CampaignJoinForm, {
      campaign,
      refToken: 'FRIENDCODE',
      onRegistered,
      idPrefix: 'test',
    }));

    await userEvent.type(screen.getByLabelText(/public\.email_label/), 'ana@example.com');
    await userEvent.click(screen.getByRole('button', { name: 'public.join_button' }));

    // Feature 010: the e-mail goes back to the page (in memory) and the active language is sent.
    await waitFor(() => expect(onRegistered).toHaveBeenCalledWith('secret-tok', 'PUBLIC1', 'ana@example.com'));
    const [, init] = fetchMock.mock.calls[0] as [string, RequestInit];
    expect(JSON.parse(init.body as string)).toMatchObject({ campaignSlug: 'summer', referralToken: 'FRIENDCODE' });
    expect(['pt', 'en', 'es']).toContain(JSON.parse(init.body as string).language);
  });
});
