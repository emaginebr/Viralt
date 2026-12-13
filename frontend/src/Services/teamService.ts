import type {
  InviteAcceptResult,
  InviteLinkInfo,
  InviteLinkResult,
  InvitePreview,
  InvitePreviewResult,
  Membership,
  MembershipListResult,
  PendingInviteListResult,
  PendingTeamInvite,
  TeamBrand,
  TeamGetResult,
  TeamInvite,
  TeamInviteKind,
  TeamInviteResult,
  TeamInviteStatus,
  TeamMember,
  TeamMemberResult,
  TeamStatusResult,
} from '../types/team';
import { toPlanKey } from './billingService';
import { getApiUrl, getHeaders, handleUnauthorized, panelError, readApiError } from './apiHelpers';

const TEAM_BASE = `${getApiUrl()}/api/Team`;
const INVITE_BASE = `${getApiUrl()}/api/TeamInvite`;

interface TeamServiceConfig {
  onUnauthorized?: () => void;
}

interface StatusBody {
  sucesso?: boolean;
  mensagem?: string | null;
  erros?: string[] | null;
}

interface TeamBody extends StatusBody {
  members?: Array<Partial<TeamMember>> | null;
  invites?: Array<Partial<RawInvite>> | null;
  brands?: Array<Partial<TeamBrand>> | null;
  /** Feature 017: null = unlimited. */
  maxMembers?: number | null;
  count?: number;
  teamIncluded?: boolean | null;
}

interface InviteBody extends StatusBody {
  invite?: Partial<RawInvite> | null;
  url?: string | null;
}

interface MemberBody extends StatusBody {
  member?: Partial<TeamMember> | null;
}

interface MembershipsBody extends StatusBody {
  teams?: Array<Partial<RawMembership>> | null;
}

interface PreviewBody extends StatusBody {
  ownerName?: string | null;
  kind?: unknown;
  emailHint?: string | null;
  status?: unknown;
}

interface AcceptBody extends StatusBody {
  ownerUserId?: number;
  ownerName?: string | null;
}

interface PendingBody extends StatusBody {
  invites?: Array<Partial<PendingTeamInvite>> | null;
}

/** Invite as sent by the API: `kind`/`status` may come as names or as the numeric enum. */
type RawInvite = Omit<TeamInvite, 'kind' | 'status'> & { kind: unknown; status: unknown };

const STATUSES: readonly TeamInviteStatus[] = ['pending', 'expired', 'revoked', 'accepted'];

/** `kind`: "email"/"link" or 1/2 (data-model). */
export const toInviteKind = (value: unknown): TeamInviteKind => {
  if (value === 2 || (typeof value === 'string' && value.toLowerCase() === 'link')) return 'link';
  return 'email';
};

/** `status`: a name, or the stored enum (1 pending, 2 accepted, 3 revoked); unknown → expired. */
export const toInviteStatus = (value: unknown): TeamInviteStatus => {
  if (typeof value === 'string') {
    const lower = value.toLowerCase() as TeamInviteStatus;
    return STATUSES.includes(lower) ? lower : 'expired';
  }
  if (value === 1) return 'pending';
  if (value === 2) return 'accepted';
  if (value === 3) return 'revoked';
  return 'expired';
};

const toIds = (value: unknown): number[] =>
  (Array.isArray(value) ? value.map(Number).filter((id) => Number.isInteger(id) && id > 0) : []);

const status = (body: StatusBody | null | undefined, ok: boolean = true): TeamStatusResult => ({
  sucesso: body?.sucesso !== false && ok,
  mensagem: body?.mensagem ?? null,
  erros: body?.erros ?? null,
});

export const toTeamMember = (value: Partial<TeamMember> | null | undefined): TeamMember | null => {
  if (!value || typeof value.userId !== 'number') return null;
  return {
    userId: value.userId,
    name: value.name ?? '',
    email: value.email ?? '',
    joinedAt: value.joinedAt ?? '',
    writeBrandIds: toIds(value.writeBrandIds),
  };
};

export const toTeamInvite = (value: Partial<RawInvite> | null | undefined): TeamInvite | null => {
  if (!value || typeof value.inviteId !== 'number') return null;
  return {
    inviteId: value.inviteId,
    kind: toInviteKind(value.kind),
    email: value.email || null,
    tokenPrefix: value.tokenPrefix ?? '',
    status: toInviteStatus(value.status),
    expiresAt: value.expiresAt ?? '',
    maxUses: typeof value.maxUses === 'number' ? value.maxUses : null,
    useCount: value.useCount ?? 0,
    createdAt: value.createdAt ?? '',
  };
};

const toTeamBrand = (value: Partial<TeamBrand> | null | undefined): TeamBrand | null => {
  if (!value || typeof value.brandId !== 'number') return null;
  return { brandId: value.brandId, name: value.name ?? '', logoImageUrl: value.logoImageUrl || null };
};

type RawMembership = Omit<Membership, 'ownerPlan'> & { ownerPlan?: unknown };

export const toMembership = (value: Partial<RawMembership> | null | undefined): Membership | null => {
  if (!value || typeof value.ownerUserId !== 'number') return null;
  return {
    ownerUserId: value.ownerUserId,
    ownerName: value.ownerName ?? '',
    joinedAt: value.joinedAt ?? '',
    writeBrandIds: toIds(value.writeBrandIds),
    // Feature 017: plan of the owner and suspension (owner's plan without team).
    ownerPlan: toPlanKey(value.ownerPlan),
    suspended: value.suspended === true,
  };
};

export const toPendingInvite = (value: Partial<PendingTeamInvite> | null | undefined): PendingTeamInvite | null => {
  if (!value || typeof value.inviteId !== 'number' || value.inviteId <= 0) return null;
  return {
    inviteId: value.inviteId,
    ownerUserId: typeof value.ownerUserId === 'number' ? value.ownerUserId : 0,
    ownerName: value.ownerName ?? '',
    expiresAt: value.expiresAt ?? '',
    createdAt: value.createdAt ?? '',
  };
};

const notNull = <T>(item: T | null): item is T => item !== null;

/**
 * Team Service — team of the organizer, memberships and invites (feature 016). A non-2xx answer
 * throws an `ApiError` carrying the `code` (`PLAN_LIMIT_REACHED` with `limit: team`, `INVITE_INVALID`…). `getInvitePreview` is
 * anonymous; every other route needs the panel session.
 */
class TeamService {
  private config: TeamServiceConfig;

  constructor(config: TeamServiceConfig = { onUnauthorized: handleUnauthorized }) {
    this.config = config;
  }

  private async handleResponse<T>(response: Response, authenticated: boolean = true): Promise<T> {
    if (response.status === 401 && authenticated) {
      this.config.onUnauthorized?.();
      throw new Error('Unauthorized');
    }
    if (!response.ok) {
      const error = await readApiError(response);
      throw authenticated ? panelError(error) : error;
    }
    const text = await response.text();
    return (text ? JSON.parse(text) : null) as T;
  }

  /** Team of the signed-in owner (`GET api/Team`). */
  async getTeam(): Promise<TeamGetResult> {
    const response = await fetch(TEAM_BASE, { headers: getHeaders(true) });
    const body = await this.handleResponse<TeamBody | null>(response);
    const members = (body?.members ?? []).map(toTeamMember).filter(notNull);
    return {
      ...status(body),
      members,
      invites: (body?.invites ?? []).map(toTeamInvite).filter(notNull),
      brands: (body?.brands ?? []).map(toTeamBrand).filter(notNull),
      // Feature 017: null (or absent) = unlimited on the paid plans.
      maxMembers: typeof body?.maxMembers === 'number' && body.maxMembers > 0 ? body.maxMembers : null,
      count: typeof body?.count === 'number' ? body.count : members.length,
      teamIncluded: body?.teamIncluded !== false,
    };
  }

  /** Invites by e-mail (`POST api/Team/invite-email`); re-inviting a pending address replaces its invite. */
  async inviteEmail(email: string): Promise<TeamInviteResult> {
    const response = await fetch(`${TEAM_BASE}/invite-email`, {
      method: 'POST', headers: getHeaders(true), body: JSON.stringify({ email: email.trim() }),
    });
    const body = await this.handleResponse<InviteBody | null>(response);
    const invite = toTeamInvite(body?.invite);
    return { ...status(body, invite !== null), invite };
  }

  /** Creates a shareable link (`POST api/Team/invite-link`); `url` is returned only here. */
  async inviteLink(data: InviteLinkInfo): Promise<InviteLinkResult> {
    const response = await fetch(`${TEAM_BASE}/invite-link`, {
      method: 'POST',
      headers: getHeaders(true),
      body: JSON.stringify({ expiresInDays: data.expiresInDays, maxUses: data.maxUses }),
    });
    const body = await this.handleResponse<InviteBody | null>(response);
    const invite = toTeamInvite(body?.invite);
    const url = body?.url ?? '';
    return { ...status(body, invite !== null && url !== ''), invite, url };
  }

  /** Revokes an invite (`DELETE api/Team/invite/{id}`); 404 `INVITE_NOT_FOUND`. */
  async revokeInvite(inviteId: number): Promise<TeamStatusResult> {
    const response = await fetch(`${TEAM_BASE}/invite/${inviteId}`, { method: 'DELETE', headers: getHeaders(true) });
    return status(await this.handleResponse<StatusBody | null>(response));
  }

  /** Removes a member and their permissions (`DELETE api/Team/member/{id}`); 404 `MEMBER_NOT_FOUND`. */
  async removeMember(memberUserId: number): Promise<TeamStatusResult> {
    const response = await fetch(`${TEAM_BASE}/member/${memberUserId}`, { method: 'DELETE', headers: getHeaders(true) });
    return status(await this.handleResponse<StatusBody | null>(response));
  }

  /** Replaces the brands the member can write to (`PUT api/Team/member/{id}/permissions`). */
  async setPermissions(memberUserId: number, writeBrandIds: number[]): Promise<TeamMemberResult> {
    const response = await fetch(`${TEAM_BASE}/member/${memberUserId}/permissions`, {
      method: 'PUT', headers: getHeaders(true), body: JSON.stringify({ writeBrandIds: toIds(writeBrandIds) }),
    });
    const body = await this.handleResponse<MemberBody | null>(response);
    const member = toTeamMember(body?.member);
    return { ...status(body, member !== null), member };
  }

  /** Teams the signed-in user is a member of (`GET api/Team/memberships`). */
  async listMemberships(): Promise<MembershipListResult> {
    const response = await fetch(`${TEAM_BASE}/memberships`, { headers: getHeaders(true) });
    const body = await this.handleResponse<MembershipsBody | null>(response);
    return { ...status(body), teams: (body?.teams ?? []).map(toMembership).filter(notNull) };
  }

  /** Leaves the team of an owner (`POST api/Team/leave/{ownerUserId}`). */
  async leave(ownerUserId: number): Promise<TeamStatusResult> {
    const response = await fetch(`${TEAM_BASE}/leave/${ownerUserId}`, { method: 'POST', headers: getHeaders(true) });
    return status(await this.handleResponse<StatusBody | null>(response));
  }

  /** Anonymous preview of an invite (`GET api/TeamInvite/{token}`); 404 `INVITE_INVALID`. */
  async getInvitePreview(token: string): Promise<InvitePreviewResult> {
    const response = await fetch(`${INVITE_BASE}/${encodeURIComponent(token)}`, { headers: getHeaders(false) });
    const body = await this.handleResponse<PreviewBody | null>(response, false);
    const preview: InvitePreview | null = body && typeof body.ownerName === 'string'
      ? {
          ownerName: body.ownerName,
          kind: toInviteKind(body.kind),
          emailHint: body.emailHint || null,
          status: toInviteStatus(body.status),
        }
      : null;
    return { ...status(body, preview !== null), preview };
  }

  /** Accepts an invite (`POST api/TeamInvite/accept`, interactive session + confirmed e-mail). */
  async acceptInvite(token: string): Promise<InviteAcceptResult> {
    const response = await fetch(`${INVITE_BASE}/accept`, {
      method: 'POST', headers: getHeaders(true), body: JSON.stringify({ token }),
    });
    const body = await this.handleResponse<AcceptBody | null>(response);
    const ownerUserId = typeof body?.ownerUserId === 'number' ? body.ownerUserId : 0;
    return { ...status(body, ownerUserId > 0), ownerUserId, ownerName: body?.ownerName ?? '' };
  }

  /** E-mail invites pending for the account e-mail (`GET api/TeamInvite/pending`). */
  async listPendingInvites(): Promise<PendingInviteListResult> {
    const response = await fetch(`${INVITE_BASE}/pending`, { headers: getHeaders(true) });
    const body = await this.handleResponse<PendingBody | null>(response);
    const list = body?.invites;
    const raw: Array<Partial<PendingTeamInvite>> = Array.isArray(list) ? list : [];
    return { ...status(body), invites: raw.map(toPendingInvite).filter(notNull) };
  }

  /**
   * Accepts a pending e-mail invite by id (`POST api/TeamInvite/accept-pending/{inviteId}`); same
   * refusal codes as `acceptInvite` (`INVITE_INVALID`, `ALREADY_MEMBER`, `PLAN_LIMIT_REACHED`…).
   */
  async acceptPendingInvite(inviteId: number): Promise<InviteAcceptResult> {
    const response = await fetch(`${INVITE_BASE}/accept-pending/${inviteId}`, { method: 'POST', headers: getHeaders(true) });
    const body = await this.handleResponse<AcceptBody | null>(response);
    const ownerUserId = typeof body?.ownerUserId === 'number' ? body.ownerUserId : 0;
    return { ...status(body, ownerUserId > 0), ownerUserId, ownerName: body?.ownerName ?? '' };
  }
}

export const teamService = new TeamService();
export default TeamService;
