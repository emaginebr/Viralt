/** Team Types — team of the organizer and invites (feature 016, contracts/api-team.md, `api/Team`, `api/TeamInvite`) */

import type { PlanKey } from './billing';

/** Link invite: allowed validity in days (default 7). */
export const TEAM_LINK_MIN_DAYS = 1;
export const TEAM_LINK_MAX_DAYS = 30;
export const TEAM_LINK_DEFAULT_DAYS = 7;
/** Link invite: allowed `maxUses` (null = unlimited). */
export const TEAM_LINK_MIN_USES = 1;
export const TEAM_LINK_MAX_USES = 100;

/** Codes of the refusals of `api/Team*`. */
export type TeamErrorCode =
  | 'INVALID_EMAIL'
  | 'CANNOT_INVITE_SELF'
  | 'ALREADY_MEMBER'
  | 'PLAN_LIMIT_REACHED'
  | 'TEAM_INVITE_LIMIT'
  | 'INVITE_NOT_FOUND'
  | 'MEMBER_NOT_FOUND'
  | 'BRAND_NOT_FOUND'
  | 'INVITE_INVALID'
  | 'INVITE_EMAIL_MISMATCH'
  | 'CANNOT_JOIN_OWN_TEAM'
  | 'INTERACTIVE_SESSION_REQUIRED'
  | 'EMAIL_NOT_CONFIRMED';

/** Kind of invite: by e-mail (1) or shareable link (2). */
export type TeamInviteKind = 'email' | 'link';

/** Effective status of an invite (revoked, accepted, expired/exhausted, else pending). */
export type TeamInviteStatus = 'pending' | 'expired' | 'revoked' | 'accepted';

/** Member of the owner's team (`members` of `GET api/Team`). */
export interface TeamMember {
  userId: number;
  name: string;
  email: string;
  /** UTC, without zone designator. */
  joinedAt: string;
  /** Brands of the owner the member can write to (the others are read-only). */
  writeBrandIds: number[];
}

/** Invite of the owner's team (`invites` of `GET api/Team`); the token itself is never listed. */
export interface TeamInvite {
  inviteId: number;
  kind: TeamInviteKind;
  /** Kind `email` only. */
  email: string | null;
  /** First 12 characters of the token (display only). */
  tokenPrefix: string;
  status: TeamInviteStatus;
  expiresAt: string;
  /** Kind `link`: null = unlimited. */
  maxUses: number | null;
  useCount: number;
  createdAt: string;
}

/** Brand of the owner listed by `GET api/Team` (to grant write permissions). */
export interface TeamBrand {
  brandId: number;
  name: string;
  logoImageUrl: string | null;
}

/** Team of the signed-in owner (`GET api/Team`). */
export interface TeamInfo {
  members: TeamMember[];
  invites: TeamInvite[];
  brands: TeamBrand[];
  /** Feature 017: null = unlimited (paid plans). */
  maxMembers: number | null;
  count: number;
  /** Feature 017: false on Free (empty state; existing members are suspended). Absent = true. */
  teamIncluded?: boolean;
}

/** A team the signed-in user is a member of (`GET api/Team/memberships`). */
export interface Membership {
  ownerUserId: number;
  ownerName: string;
  joinedAt: string;
  writeBrandIds: number[];
  /** Feature 017: effective plan of the owner (absent on older answers). */
  ownerPlan?: PlanKey | null;
  /** Feature 017: the owner's plan has no team, so the member has no access for now. */
  suspended?: boolean;
}

/** Anonymous preview of an invite (`GET api/TeamInvite/{token}`). */
export interface InvitePreview {
  ownerName: string;
  kind: TeamInviteKind;
  /** Masked e-mail (`a***@exemplo.com`) of an e-mail invite; null for links. */
  emailHint: string | null;
  status: TeamInviteStatus;
}

/** Body of `POST api/Team/invite-link`. */
export interface InviteLinkInfo {
  /** 1–30 (default 7). */
  expiresInDays: number;
  /** 1–100, or null = unlimited. */
  maxUses: number | null;
}

/** Answer of `POST api/Team/invite-link`: `url` (with the token) is shown only once. */
export interface InviteLinkResult {
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
  invite: TeamInvite | null;
  url: string;
}

/** Answer of `GET api/Team`. */
export interface TeamGetResult extends TeamInfo {
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
}

/** Answer of `POST api/Team/invite-email`. */
export interface TeamInviteResult {
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
  invite: TeamInvite | null;
}

/** Answer of `PUT api/Team/member/{id}/permissions`. */
export interface TeamMemberResult {
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
  member: TeamMember | null;
}

/** Answer of `GET api/Team/memberships`. */
export interface MembershipListResult {
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
  teams: Membership[];
}

/** Answer of `GET api/TeamInvite/{token}`. */
export interface InvitePreviewResult {
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
  preview: InvitePreview | null;
}

/** E-mail invite pending for the account e-mail (`GET api/TeamInvite/pending`); no token. */
export interface PendingTeamInvite {
  inviteId: number;
  ownerUserId: number;
  ownerName: string;
  /** UTC, without zone designator. */
  expiresAt: string;
  createdAt: string;
}

/** Answer of `GET api/TeamInvite/pending`. */
export interface PendingInviteListResult {
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
  invites: PendingTeamInvite[];
}

/** Answer of `POST api/TeamInvite/accept` and `POST api/TeamInvite/accept-pending/{inviteId}`. */
export interface InviteAcceptResult {
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
  ownerUserId: number;
  ownerName: string;
}

/** Answer of the removals (revoke invite, remove member, leave). */
export interface TeamStatusResult {
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
}
