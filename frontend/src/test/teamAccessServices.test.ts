// T028 / T034 (feature 016, US2/US3): access helpers, campaign list filtered by team owner
// (`where: { userId: { eq } }`), `owner`/`access` normalized (missing access = owner), image upload
// with `brandId` and the 403 ACCESS_* errors of the panel services.
import {
  accessOf, groupByOwner, isOwnItem, isTeamItem, toAccessInfo, type AccessCarrier,
} from '../types/access';
import { ACCESS_DENIED_EVENT, ApiError, AUTH_STORAGE_KEY, isAccessDeniedError, panelError } from '../Services/apiHelpers';
import { imageService } from '../Services/imageService';
import { campaignService } from '../Services/campaignService';
import type { AuthSession } from '../types/auth';

const mocks = vi.hoisted(() => ({
  graphqlQuery: vi.fn(),
}));

vi.mock('../Services/graphqlClient', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../Services/graphqlClient')>()),
  graphqlQuery: mocks.graphqlQuery,
}));

describe('access helpers', () => {
  it('missing access is the owner with full access (compatible with data before teams)', () => {
    expect(toAccessInfo(undefined)).toEqual({ role: 'owner', canWrite: true, canViewPersonalData: true });
    expect(accessOf({})).toEqual({ role: 'owner', canWrite: true, canViewPersonalData: true });
  });

  it('reader defaults to no write and no personal data; enum names are case-insensitive', () => {
    expect(toAccessInfo({ role: 'reader' })).toEqual({ role: 'reader', canWrite: false, canViewPersonalData: false });
    expect(toAccessInfo({ role: 'WRITER' as never })).toEqual({ role: 'writer', canWrite: true, canViewPersonalData: true });
  });

  it('isTeamItem / isOwnItem compare the owner with the signed-in user', () => {
    const own: AccessCarrier = { owner: { userId: 7, name: 'Ana' }, access: { role: 'owner', canWrite: true, canViewPersonalData: true } };
    const team: AccessCarrier = { owner: { userId: 3, name: 'Carla Mendes' }, access: { role: 'writer', canWrite: true, canViewPersonalData: true } };
    expect(isTeamItem(own, 7)).toBe(false);
    expect(isTeamItem(team, 7)).toBe(true);
    expect(isOwnItem(own, 7)).toBe(true);
    expect(isOwnItem(team, 7)).toBe(false);
    // No owner: the role decides.
    expect(isTeamItem({}, 7)).toBe(false);
    expect(isTeamItem({ access: { role: 'reader' } }, 7)).toBe(true);
  });

  it('groupByOwner: own items first, then one group per owner in alphabetical order', () => {
    const items = [
      { id: 1, owner: { userId: 9, name: 'Zé' } },
      { id: 2 },
      { id: 3, owner: { userId: 3, name: 'Carla' } },
      { id: 4, owner: { userId: 9, name: 'Zé' } },
      { id: 5, owner: { userId: 7, name: 'Ana' } },
    ];
    const { own, teams } = groupByOwner(items, 7);
    expect(own.map((item) => item.id)).toEqual([2, 5]);
    expect(teams.map((group) => [group.owner.name, group.items.map((item) => item.id)])).toEqual([
      ['Carla', [3]],
      ['Zé', [1, 4]],
    ]);
  });
});

describe('campaignService.list: team filter and access', () => {
  beforeEach(() => {
    mocks.graphqlQuery.mockReset();
    mocks.graphqlQuery.mockResolvedValue({ campaigns: { items: [], totalCount: 0 } });
  });

  it('asks owner, access and createdByUserId and filters by userId on the server', async () => {
    await campaignService.list(50, 0, { ownerUserId: 3 });
    const [, query, variables] = mocks.graphqlQuery.mock.calls[0] as [string, string, Record<string, number>];
    expect(query).toContain('where: { userId: { eq: $ownerUserId } }');
    expect(query).toMatch(/owner\s*\{\s*userId\s+name\s*\}/);
    expect(query).toMatch(/access\s*\{\s*role\s+canWrite\s+canViewPersonalData\s*\}/);
    expect(query).toContain('createdByUserId');
    expect(variables).toEqual({ skip: 0, take: 50, ownerUserId: 3 });
  });

  it('combines brand and team in a single where', async () => {
    await campaignService.list(50, 0, { brandId: 2, ownerUserId: 3 });
    const [, query, variables] = mocks.graphqlQuery.mock.calls[0] as [string, string, Record<string, number>];
    expect(query).toContain('where: { brandId: { eq: $brandId }, userId: { eq: $ownerUserId } }');
    expect(variables).toEqual({ skip: 0, take: 50, brandId: 2, ownerUserId: 3 });
  });

  it('without filters there is no where', async () => {
    await campaignService.list(50);
    const [, query] = mocks.graphqlQuery.mock.calls[0] as [string, string];
    expect(query).not.toContain('where:');
  });

  it('normalizes owner and access of each campaign', async () => {
    mocks.graphqlQuery.mockResolvedValue({
      campaigns: {
        totalCount: 2,
        items: [
          { campaignId: 1, title: 'A', brandId: 1, brand: null, owner: { userId: 3, name: 'Carla' }, access: { role: 'READER', canWrite: false, canViewPersonalData: false } },
          { campaignId: 2, title: 'B', brandId: 1, brand: null },
        ],
      },
    });
    const result = await campaignService.list(50);
    expect(result.campaigns[0].owner).toEqual({ userId: 3, name: 'Carla' });
    expect(result.campaigns[0].access).toEqual({ role: 'reader', canWrite: false, canViewPersonalData: false });
    expect(result.campaigns[1].access).toBeUndefined();
    expect(accessOf(result.campaigns[1]).canWrite).toBe(true);
  });
});

describe('panelError: 403 ACCESS_*', () => {
  it('notifies the pages (event with the code) and keeps the same error instance', () => {
    const listener = vi.fn();
    window.addEventListener(ACCESS_DENIED_EVENT, listener);
    const error = new ApiError(403, 'Forbidden', null, 'ACCESS_WRITE_REQUIRED');
    const result = panelError(error);
    window.removeEventListener(ACCESS_DENIED_EVENT, listener);

    expect(result).toBe(error);
    expect(isAccessDeniedError(result)).toBe(true);
    expect(listener).toHaveBeenCalledTimes(1);
    expect((listener.mock.calls[0][0] as CustomEvent).detail).toEqual({ code: 'ACCESS_WRITE_REQUIRED' });
  });

  it('other errors pass through without the event', () => {
    const listener = vi.fn();
    window.addEventListener(ACCESS_DENIED_EVENT, listener);
    panelError(new ApiError(404, 'Not found', null, 'BRAND_NOT_FOUND'));
    window.removeEventListener(ACCESS_DENIED_EVENT, listener);
    expect(listener).not.toHaveBeenCalled();
  });
});

describe('imageService.uploadCampaignImage: brandId', () => {
  class FakeXhr {
    static last: FakeXhr | null = null;
    body: unknown = null;
    upload: { onprogress: ((event: ProgressEvent) => void) | null } = { onprogress: null };
    constructor() { FakeXhr.last = this; }
    open(): void { /* recorded by the body only */ }
    setRequestHeader(): void { /* not checked here */ }
    send(body: unknown): void { this.body = body; }
    abort(): void { /* not used */ }
  }

  const session: AuthSession = {
    token: 'jwt-abc',
    expiresAt: new Date(Date.now() + 86400000).toISOString(),
    user: { userId: 7, name: 'Ana', email: 'ana@example.com' },
  };

  beforeEach(() => {
    vi.stubGlobal('XMLHttpRequest', FakeXhr);
    localStorage.setItem(AUTH_STORAGE_KEY, JSON.stringify(session));
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    localStorage.clear();
  });

  const file = () => new File(['png-bytes'], 'logo.png', { type: 'image/png' });

  it('sends brandId as a form field when a brand is chosen', () => {
    void imageService.uploadCampaignImage(file(), { brandId: 12 }).catch((): void => undefined);
    const body = FakeXhr.last?.body as FormData;
    expect(body.get('brandId')).toBe('12');
    expect(body.get('file')).toBeInstanceOf(File);
  });

  it('no brand: no brandId field (the user own folder)', () => {
    void imageService.uploadCampaignImage(file(), {}).catch((): void => undefined);
    expect((FakeXhr.last?.body as FormData).has('brandId')).toBe(false);
  });
});
