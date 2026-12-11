// campaignService: admin GraphQL queries and REST bodies against the current backend.
import { campaignService } from '../Services/campaignService';
import type { CampaignInsertInfo } from '../types/campaign';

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

const HIDDEN_FIELDS = ['userId', 'password', 'geoCountries', 'welcomeEmailSubject', 'welcomeEmailBody'];

/** Query without the `owner { userId name }` block (feature 016): `userId` is legit only inside it. */
const withoutOwner = (query: string): string => query.replace(/\bowner\s*\{[^}]*\}/g, '');

const insertData = (): CampaignInsertInfo => ({
  userId: 0,
  title: 'Summer',
  description: '',
  startTime: null as string | null,
  endTime: null as string | null,
  status: 1,
  nameRequired: true,
  emailRequired: true,
  phoneRequired: false,
  minAge: null as number | null,
  bgImage: '',
  topImage: '',
  youtubeUrl: '',
  customCss: '',
  minEntry: null as number | null,
  slug: null as string | null,
  timezone: null as string | null,
  maxEntriesPerUser: null as number | null,
  winnerCount: 1,
  isPublished: true,
  password: null as string | null,
  themePrimaryColor: null as string | null,
  themeSecondaryColor: null as string | null,
  themeBgColor: null as string | null,
  themeFont: null as string | null,
  logoImage: null as string | null,
  termsUrl: null as string | null,
  redirectUrl: null as string | null,
  welcomeEmailEnabled: false,
  welcomeEmailSubject: null as string | null,
  welcomeEmailBody: null as string | null,
  geoCountries: null as string | null,
  blockVpn: false,
  requireEmailVerification: false,
  entryType: 2,
  gaTrackingId: null as string | null,
  fbPixelId: null as string | null,
  tiktokPixelId: null as string | null,
  gtmId: null as string | null,
  brandId: null as number | null,
  language: null as string | null,
  bgImageMode: 1,
  bgOverlay: 2,
});

describe('campaignService', () => {
  let fetchMock: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  const lastCall = (): { url: string; init: RequestInit } => {
    const [url, init] = fetchMock.mock.calls[fetchMock.mock.calls.length - 1] as [string, RequestInit];
    return { url, init };
  };

  it('getById returns the first item of the campaignById list', async () => {
    fetchMock.mockResolvedValue(jsonResponse({
      data: { campaignById: [{ campaignId: 5, title: 'First', entryType: 1 }, { campaignId: 6, title: 'Second', entryType: 1 }] },
    }));

    const result = await campaignService.getById(5);

    const body = JSON.parse(lastCall().init.body as string) as GraphQLBody;
    expect(body.query).toMatch(/\bcampaignById\(/);
    expect(body.variables).toEqual({ id: 5 });
    for (const field of HIDDEN_FIELDS) expect(withoutOwner(body.query)).not.toMatch(new RegExp(`\\b${field}\\b`));

    expect(result.sucesso).toBe(true);
    expect(result.campaign.campaignId).toBe(5);
    expect(result.campaign.title).toBe('First');
  });

  it('getById returns null when the list is empty', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ data: { campaignById: [] } }));

    const result = await campaignService.getById(99);

    expect(result.campaign).toBeNull();
    expect(result.entryMethods).toEqual([]);
  });

  it('getById asks campaignEntries (with unlockAfterPoints) and exposes entryMethods sorted by sortOrder', async () => {
    fetchMock.mockResolvedValue(jsonResponse({
      data: {
        campaignById: [{
          campaignId: 5,
          title: 'First',
          entryType: 1,
          campaignEntries: [
            { entryId: 21, entryType: 1, title: 'Later', entries: 5, daily: false, mandatory: false, unlockAfterPoints: 4, sortOrder: 2, targetUrl: 'https://b.example', icon: 'visit-page' },
            { entryId: 20, entryType: 1, title: 'Site', entries: 2, daily: false, mandatory: true, unlockAfterPoints: 0, sortOrder: 0, targetUrl: 'https://a.example', icon: null },
            { entryId: 22, entryType: 1, title: 'Daily', entries: 1, daily: true, mandatory: false, unlockAfterPoints: null, sortOrder: 1, targetUrl: 'https://c.example', icon: null },
          ],
        }],
      },
    }));

    const result = await campaignService.getById(5);

    const body = JSON.parse(lastCall().init.body as string) as GraphQLBody;
    expect(body.query).toMatch(/campaignEntries\s*\{/);
    for (const field of ['entryId', 'entryType', 'entries', 'daily', 'mandatory', 'unlockAfterPoints', 'sortOrder', 'targetUrl', 'icon']) {
      expect(body.query).toMatch(new RegExp(`\\b${field}\\b`));
    }
    for (const field of ['externalEntryId', 'externalProvider', 'entryValue', 'clientEntries', 'campaignEntryOptions']) {
      expect(body.query).not.toMatch(new RegExp(`\\b${field}\\b`));
    }

    expect(result.campaign).not.toHaveProperty('campaignEntries');
    expect(result.entryMethods.map((e) => e.entryId)).toEqual([20, 22, 21]);
    expect(result.entryMethods[0]).toEqual({
      entryId: 20,
      campaignId: 5,
      entryType: 1,
      title: 'Site',
      entries: 2,
      daily: false,
      mandatory: true,
      unlockAfterPoints: 0,
      sortOrder: 0,
      targetUrl: 'https://a.example',
      icon: null,
    });
    expect(result.entryMethods[1].unlockAfterPoints).toBe(0);
    expect(result.entryMethods[2].unlockAfterPoints).toBe(4);
  });

  it('list uses offset paging (skip/take, items/totalCount) and caps take at 50', async () => {
    fetchMock.mockResolvedValue(jsonResponse({
      data: { campaigns: { items: [{ campaignId: 1, title: 'A' }], totalCount: 12 } },
    }));

    const result = await campaignService.list(100);

    const body = JSON.parse(lastCall().init.body as string) as GraphQLBody;
    expect(body.query).toMatch(/campaigns\(skip: \$skip, take: \$take\)/);
    expect(body.query).toMatch(/\bitems\b/);
    expect(body.variables).toEqual({ skip: 0, take: 50 });
    expect(result.campaigns.map((c) => c.campaignId)).toEqual([1]);
    expect(result.totalCount).toBe(12);
  });

  it('list asks only the brand summary (no profiles) and the fields the list page uses (HC0047)', async () => {
    fetchMock.mockResolvedValue(jsonResponse({
      data: {
        campaigns: {
          items: [{
            campaignId: 1, title: 'A', slug: 'a', status: 2, entryType: 1, startTime: null, endTime: '2026-12-31T00:00:00',
            isPublished: true, totalEntries: 7, totalParticipants: 3, brandId: 4,
            brand: { brandId: 4, name: 'Pontua', logoImageUrl: null },
          }],
          totalCount: 1,
        },
      },
    }));

    const result = await campaignService.list(50);

    const body = JSON.parse(lastCall().init.body as string) as GraphQLBody;
    expect(body.query).toMatch(/brand\s*\{\s*brandId\s+name\s+logoImageUrl\s*\}/);
    for (const field of ['profiles', 'network', 'websiteUrl', 'contactEmail', 'customCss', 'description', 'campaignEntries']) {
      expect(body.query).not.toMatch(new RegExp(`\\b${field}\\b`));
    }
    for (const field of HIDDEN_FIELDS) expect(withoutOwner(body.query)).not.toMatch(new RegExp(`\\b${field}\\b`));
    for (const field of ['campaignId', 'title', 'slug', 'status', 'entryType', 'endTime', 'totalEntries', 'totalParticipants']) {
      expect(body.query).toMatch(new RegExp(`\\b${field}\\b`));
    }

    const [campaign] = result.campaigns;
    expect(campaign.brand).toEqual({ brandId: 4, name: 'Pontua', logoImageUrl: null });
    expect(campaign.brand).not.toHaveProperty('profiles');
    expect(campaign.totalParticipants).toBe(3);
    expect(campaign.description).toBe('');
  });

  it('getById keeps the full brand (profiles, site, e-mail)', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ data: { campaignById: [] } }));

    await campaignService.getById(5);

    const body = JSON.parse(lastCall().init.body as string) as GraphQLBody;
    expect(body.query).toMatch(/profiles\s*\{\s*network\s+url\s+label\s*\}/);
    expect(body.query).toMatch(/\bwebsiteUrl\b/);
    expect(body.query).toMatch(/\bcontactEmail\b/);
  });

  it('insert sends entryType as a string and unwraps the CampaignInfo DTO', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ ...insertData(), campaignId: 10, entryType: '2', slug: 'summer' }));

    const result = await campaignService.insert(insertData());

    const { url, init } = lastCall();
    expect(url).toMatch(/\/api\/Campaign\/insert$/);
    expect(init.method).toBe('POST');
    const sent = JSON.parse(init.body as string) as Record<string, unknown>;
    expect(sent.entryType).toBe('2');
    expect(sent.totalEntries).toBe(0);

    expect(result.sucesso).toBe(true);
    expect(result.campaign.campaignId).toBe(10);
    expect(result.campaign.entryType).toBe(2);
  });

  // T023 (feature 015, US3): the brand filter goes to the server.
  it('list with brandId filters on the server (where brandId eq) and keeps the list fields', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ data: { campaigns: { items: [], totalCount: 0 } } }));

    await campaignService.list(50, 0, { brandId: 7 });

    const body = JSON.parse(lastCall().init.body as string) as GraphQLBody;
    expect(body.query).toMatch(/\$brandId: Long!/);
    expect(body.query).toMatch(/where: \{ brandId: \{ eq: \$brandId \} \}/);
    expect(body.query).toMatch(/brand\s*\{\s*brandId\s+name\s+logoImageUrl\s*\}/);
    expect(body.query).not.toMatch(/\bprofiles\b/);
    expect(body.variables).toEqual({ skip: 0, take: 50, brandId: 7 });
  });

  it('list without brandId (or with null) sends no where', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ data: { campaigns: { items: [], totalCount: 0 } } }));

    await campaignService.list(50, 0, { brandId: null });

    const body = JSON.parse(lastCall().init.body as string) as GraphQLBody;
    expect(body.query).not.toMatch(/\bwhere\b/);
    expect(body.query).not.toMatch(/\$brandId/);
    expect(body.variables).toEqual({ skip: 0, take: 50 });
  });

  // T029/T030 (feature 015, US4): the legacy logo is never asked nor sent.
  it('queries ask logoImageUrl but never the legacy logoImage', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ data: { campaignById: [], campaignBySlug: [] } }));

    await campaignService.getById(5);
    const byId = JSON.parse(lastCall().init.body as string) as GraphQLBody;
    expect(byId.query).toMatch(/\blogoImageUrl\b/);
    expect(byId.query).not.toMatch(/\blogoImage\b/);

    await campaignService.getBySlug('summer');
    const bySlug = JSON.parse(lastCall().init.body as string) as GraphQLBody;
    expect(bySlug.query).not.toMatch(/\blogoImage\b/);
  });

  it('insert never sends logoImage (the logo comes from the brand)', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ ...insertData(), campaignId: 10, entryType: '2' }));

    await campaignService.insert({ ...insertData(), logoImage: 'campaigns/1/old.png' });

    const sent = JSON.parse(lastCall().init.body as string) as Record<string, unknown>;
    expect(sent).not.toHaveProperty('logoImage');
    expect(sent).not.toHaveProperty('logoImageUrl');
  });

  it('insert maps { sucesso: false, mensagem } to a failed result', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ sucesso: false, mensagem: 'Campaign is empty' }));

    const result = await campaignService.insert(insertData());

    expect(result.sucesso).toBe(false);
    expect(result.mensagem).toBe('Campaign is empty');
    expect(result.campaign).toBeNull();
  });
});
