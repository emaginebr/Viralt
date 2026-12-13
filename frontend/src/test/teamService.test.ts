// T018 (feature 016): teamService — routes, Bearer header, anonymous invite preview, normalization
// of kind/status, refusal codes (ApiError.code) and 401 handling. fetch is mocked.
import TeamService, { teamService, toInviteKind, toInviteStatus } from '../Services/teamService';
import { AUTH_STORAGE_KEY, ApiError } from '../Services/apiHelpers';
import type { AuthSession } from '../types/auth';
import { toAccessInfo, toOwnerInfo } from '../types/access';

const jsonResponse = (payload: unknown, status: number = 200): Response =>
  ({
    ok: status >= 200 && status < 300,
    status,
    statusText: status === 200 ? 'OK' : 'Error',
    headers: new Headers({ 'Content-Type': 'application/json' }),
    json: async () => payload,
    text: async () => (payload === undefined ? '' : JSON.stringify(payload)),
  }) as unknown as Response;

const session: AuthSession = {
  token: 'jwt-abc',
  expiresAt: new Date(Date.now() + 86400000).toISOString(),
  user: { userId: 7, name: 'Ana', email: 'ana@example.com' },
};

const rawInvite: Record<string, string | number | null> = {
  inviteId: 3, kind: 'link', email: null, tokenPrefix: 'vrt_inv_abcd', status: 'pending',
  expiresAt: '2026-12-18T00:00:00', maxUses: 5, useCount: 1, createdAt: '2026-12-11T00:00:00',
};

describe('teamService', () => {
  let fetchMock: ReturnType<typeof vi.fn>;

  const lastCall = (): [string, RequestInit] => fetchMock.mock.calls[fetchMock.mock.calls.length - 1] as [string, RequestInit];
  const lastHeaders = (): Record<string, string> => (lastCall()[1]?.headers ?? {}) as Record<string, string>;
  const lastBody = (): unknown => JSON.parse(String(lastCall()[1]?.body));

  beforeEach(() => {
    fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);
    localStorage.setItem(AUTH_STORAGE_KEY, JSON.stringify(session));
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    localStorage.clear();
  });

  it('getTeam reads members, invites, brands, maxMembers (null = no limit), teamIncluded and count with the Bearer token', async () => {
    fetchMock.mockResolvedValue(jsonResponse({
      sucesso: true,
      members: [{ userId: 9, name: 'Bia', email: 'bia@example.com', joinedAt: '2026-12-01T00:00:00', writeBrandIds: [4] }],
      invites: [rawInvite, { ...rawInvite, inviteId: 4, kind: 1, email: 'c@example.com', status: 3, maxUses: null }],
      brands: [{ brandId: 4, name: 'Loja', logoImageUrl: null }],
      maxMembers: null,
      teamIncluded: false,
      count: 1,
    }));

    const result = await teamService.getTeam();

    const [url, init] = lastCall();
    expect(url).toMatch(/\/api\/Team$/);
    expect(init.method ?? 'GET').toBe('GET');
    expect(lastHeaders().Authorization).toBe('Bearer jwt-abc');
    expect(result.sucesso).toBe(true);
    expect(result.members).toEqual([{ userId: 9, name: 'Bia', email: 'bia@example.com', joinedAt: '2026-12-01T00:00:00', writeBrandIds: [4] }]);
    expect(result.invites.map((item) => [item.kind, item.status, item.maxUses])).toEqual([
      ['link', 'pending', 5],
      ['email', 'revoked', null],
    ]);
    expect(result.brands).toHaveLength(1);
    expect(result.maxMembers).toBeNull();
    expect(result.teamIncluded).toBe(false);
    expect(result.count).toBe(1);
  });

  it('inviteEmail posts the trimmed e-mail and returns the invite', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ sucesso: true, invite: { ...rawInvite, kind: 'email', email: 'bia@example.com', maxUses: null } }));

    const result = await teamService.inviteEmail('  bia@example.com ');

    expect(lastCall()[0]).toMatch(/\/api\/Team\/invite-email$/);
    expect(lastCall()[1].method).toBe('POST');
    expect(lastBody()).toEqual({ email: 'bia@example.com' });
    expect(result.invite?.kind).toBe('email');
    expect(result.invite?.email).toBe('bia@example.com');
  });

  it('inviteEmail refusal carries the plan limit (403 PLAN_LIMIT_REACHED, limit: team)', async () => {
    fetchMock.mockResolvedValue(jsonResponse({
      sucesso: false, mensagem: 'Sem time no plano', code: 'PLAN_LIMIT_REACHED', limit: 'team', requiredPlan: 'basic',
    }, 403));

    const error = await teamService.inviteEmail('bia@example.com').catch((err: unknown) => err);
    expect(error).toBeInstanceOf(ApiError);
    expect(error).toMatchObject({ status: 403, code: 'PLAN_LIMIT_REACHED', message: 'Sem time no plano' });
    expect((error as ApiError).planLimit?.limit).toBe('team');
  });

  it('listMemberships reads ownerPlan and suspended', async () => {
    fetchMock.mockResolvedValue(jsonResponse({
      sucesso: true,
      teams: [
        { ownerUserId: 12, ownerName: 'Carla', joinedAt: '2026-11-02T12:00:00', writeBrandIds: [1], ownerPlan: 'free', suspended: true },
        { ownerUserId: 13, ownerName: 'Davi', joinedAt: '2026-11-03T12:00:00', writeBrandIds: [], ownerPlan: 'business', suspended: false },
      ],
    }));

    const result = await teamService.listMemberships();

    expect(result.teams.map((team) => [team.ownerPlan, team.suspended])).toEqual([['free', true], ['business', false]]);
  });

  it('inviteLink sends expiresInDays/maxUses and returns the one-time url', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ sucesso: true, invite: rawInvite, url: 'https://viralt.site/invite/vrt_inv_x' }));

    const result = await teamService.inviteLink({ expiresInDays: 7, maxUses: null });

    expect(lastCall()[0]).toMatch(/\/api\/Team\/invite-link$/);
    expect(lastBody()).toEqual({ expiresInDays: 7, maxUses: null });
    expect(result.sucesso).toBe(true);
    expect(result.url).toBe('https://viralt.site/invite/vrt_inv_x');
    expect(result.invite?.inviteId).toBe(3);
  });

  it('revokeInvite, removeMember and leave hit their routes', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ sucesso: true }));

    await teamService.revokeInvite(3);
    expect(lastCall()[0]).toMatch(/\/api\/Team\/invite\/3$/);
    expect(lastCall()[1].method).toBe('DELETE');

    await teamService.removeMember(9);
    expect(lastCall()[0]).toMatch(/\/api\/Team\/member\/9$/);
    expect(lastCall()[1].method).toBe('DELETE');

    const left = await teamService.leave(12);
    expect(lastCall()[0]).toMatch(/\/api\/Team\/leave\/12$/);
    expect(lastCall()[1].method).toBe('POST');
    expect(left.sucesso).toBe(true);
  });

  it('removeMember 404 carries MEMBER_NOT_FOUND', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ sucesso: false, mensagem: 'Membro não encontrado', code: 'MEMBER_NOT_FOUND' }, 404));
    await expect(teamService.removeMember(99)).rejects.toMatchObject({ status: 404, code: 'MEMBER_NOT_FOUND' });
  });

  it('setPermissions PUTs the brand list and returns the member', async () => {
    fetchMock.mockResolvedValue(jsonResponse({
      sucesso: true, member: { userId: 9, name: 'Bia', email: 'bia@example.com', joinedAt: '', writeBrandIds: [4, 5] },
    }));

    const result = await teamService.setPermissions(9, [4, 5]);

    expect(lastCall()[0]).toMatch(/\/api\/Team\/member\/9\/permissions$/);
    expect(lastCall()[1].method).toBe('PUT');
    expect(lastBody()).toEqual({ writeBrandIds: [4, 5] });
    expect(result.member?.writeBrandIds).toEqual([4, 5]);
  });

  it('listMemberships returns the teams', async () => {
    fetchMock.mockResolvedValue(jsonResponse({
      sucesso: true, teams: [{ ownerUserId: 12, ownerName: 'Carla', joinedAt: '2026-12-01T00:00:00', writeBrandIds: [] }],
    }));

    const result = await teamService.listMemberships();

    expect(lastCall()[0]).toMatch(/\/api\/Team\/memberships$/);
    // Absent plan fields (older API) → unknown plan, not suspended.
    expect(result.teams).toEqual([{
      ownerUserId: 12, ownerName: 'Carla', joinedAt: '2026-12-01T00:00:00', writeBrandIds: [], ownerPlan: null, suspended: false,
    }]);
  });

  it('getInvitePreview is anonymous and encodes the token', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ ownerName: 'Carla', kind: 'email', emailHint: 'b***@example.com', status: 'pending' }));

    const result = await teamService.getInvitePreview('vrt_inv_a/b');

    expect(lastCall()[0]).toMatch(/\/api\/TeamInvite\/vrt_inv_a%2Fb$/);
    expect(lastHeaders().Authorization).toBeUndefined();
    expect(result.preview).toEqual({ ownerName: 'Carla', kind: 'email', emailHint: 'b***@example.com', status: 'pending' });
  });

  it('getInvitePreview 404 → INVITE_INVALID without running the 401 flow', async () => {
    const onUnauthorized = vi.fn();
    const service = new TeamService({ onUnauthorized });
    fetchMock.mockResolvedValue(jsonResponse({ sucesso: false, mensagem: 'Convite inválido', code: 'INVITE_INVALID' }, 404));

    await expect(service.getInvitePreview('x')).rejects.toMatchObject({ status: 404, code: 'INVITE_INVALID' });
    expect(onUnauthorized).not.toHaveBeenCalled();
  });

  it('acceptInvite posts the token with the Bearer token', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ sucesso: true, ownerUserId: 12, ownerName: 'Carla' }));

    const result = await teamService.acceptInvite('vrt_inv_x');

    expect(lastCall()[0]).toMatch(/\/api\/TeamInvite\/accept$/);
    expect(lastBody()).toEqual({ token: 'vrt_inv_x' });
    expect(lastHeaders().Authorization).toBe('Bearer jwt-abc');
    expect(result).toMatchObject({ sucesso: true, ownerUserId: 12, ownerName: 'Carla' });
  });

  it('acceptInvite refusal carries the code (INVITE_EMAIL_MISMATCH)', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ sucesso: false, mensagem: 'Outro e-mail', code: 'INVITE_EMAIL_MISMATCH' }, 400));
    await expect(teamService.acceptInvite('vrt_inv_x')).rejects.toMatchObject({ code: 'INVITE_EMAIL_MISMATCH' });
  });

  it('401 on an authenticated route runs the expired-session flow', async () => {
    const onUnauthorized = vi.fn();
    const service = new TeamService({ onUnauthorized });
    fetchMock.mockResolvedValue(jsonResponse(undefined, 401));

    await expect(service.getTeam()).rejects.toThrow('Unauthorized');
    expect(onUnauthorized).toHaveBeenCalledTimes(1);
  });
});

describe('team/access normalization', () => {
  it('maps kind and status from names or numbers', () => {
    expect(toInviteKind('link')).toBe('link');
    expect(toInviteKind(2)).toBe('link');
    expect(toInviteKind(1)).toBe('email');
    expect(toInviteStatus('Accepted')).toBe('accepted');
    expect(toInviteStatus(1)).toBe('pending');
    expect(toInviteStatus(3)).toBe('revoked');
    expect(toInviteStatus('whatever')).toBe('expired');
  });

  it('toAccessInfo defaults to owner; reader cannot write nor see personal data', () => {
    expect(toAccessInfo(null)).toEqual({ role: 'owner', canWrite: true, canViewPersonalData: true });
    expect(toAccessInfo({ role: 'reader' })).toEqual({ role: 'reader', canWrite: false, canViewPersonalData: false });
    expect(toAccessInfo({ role: 'writer', canWrite: true, canViewPersonalData: true }).role).toBe('writer');
    expect(toOwnerInfo({ userId: 12, name: 'Carla' })).toEqual({ userId: 12, name: 'Carla' });
    expect(toOwnerInfo(undefined)).toBeNull();
  });
});
