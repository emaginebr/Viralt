import { createContext, useState, useCallback, type PropsWithChildren } from 'react';
import { teamService } from '../Services/teamService';
import { ApiError } from '../Services/apiHelpers';
import {
  type InviteAcceptResult,
  type InviteLinkInfo,
  type InviteLinkResult,
  type InvitePreviewResult,
  type Membership,
  type MembershipListResult,
  type PendingTeamInvite,
  type TeamBrand,
  type TeamGetResult,
  type TeamInvite,
  type TeamInviteResult,
  type TeamMember,
  type TeamMemberResult,
  type TeamStatusResult,
} from '../types/team';

interface TeamContextType {
  // State — team of the signed-in owner
  members: TeamMember[];
  invites: TeamInvite[];
  /** Brands of the owner (to grant write permissions). */
  brands: TeamBrand[];
  /** Feature 017: member limit; null = unlimited (paid plans). */
  maxMembers: number | null;
  count: number;
  /** Feature 017: false when the owner's plan has no team (Free): empty state, members suspended. */
  teamIncluded: boolean;
  /** True once `loadTeam` answered at least once. */
  loaded: boolean;
  // State — teams the user is a member of
  memberships: Membership[];
  membershipsLoaded: boolean;
  // State — e-mail invites pending for the account e-mail (panel notice)
  pendingInvites: PendingTeamInvite[];
  pendingInvitesLoaded: boolean;
  loading: boolean;
  error: string | null;
  // API Methods (return the API result; errors are thrown as ApiError with `code`)
  getTeam: () => Promise<TeamGetResult>;
  inviteEmail: (email: string) => Promise<TeamInviteResult>;
  inviteLink: (data: InviteLinkInfo) => Promise<InviteLinkResult>;
  revokeInvite: (inviteId: number) => Promise<TeamStatusResult>;
  removeMember: (memberUserId: number) => Promise<TeamStatusResult>;
  setPermissions: (memberUserId: number, writeBrandIds: number[]) => Promise<TeamMemberResult>;
  listMemberships: () => Promise<MembershipListResult>;
  leave: (ownerUserId: number) => Promise<TeamStatusResult>;
  /** Anonymous: does not touch the context error state. */
  getInvitePreview: (token: string) => Promise<InvitePreviewResult>;
  acceptInvite: (token: string) => Promise<InviteAcceptResult>;
  /** Accepts a pending e-mail invite by id (same refusal codes as `acceptInvite`). */
  acceptPendingInvite: (inviteId: number) => Promise<InviteAcceptResult>;
  // State Management
  loadTeam: () => Promise<void>;
  loadMemberships: () => Promise<void>;
  /** Never throws and never sets `error` (an empty list on failure). */
  loadPendingInvites: () => Promise<void>;
  dismissPendingInvite: (inviteId: number) => void;
  clearError: () => void;
}

/** Refusals of `accept-pending` after which the invite can never be accepted. */
const FINAL_PENDING_CODES = new Set<string>(['INVITE_INVALID', 'ALREADY_MEMBER', 'CANNOT_JOIN_OWN_TEAM', 'INVITE_EMAIL_MISMATCH']);

export const TeamContext = createContext<TeamContextType | undefined>(undefined);

export const TeamProvider = ({ children }: PropsWithChildren) => {
  const [members, setMembers] = useState<TeamMember[]>([]);
  const [invites, setInvites] = useState<TeamInvite[]>([]);
  const [brands, setBrands] = useState<TeamBrand[]>([]);
  const [maxMembers, setMaxMembers] = useState<number | null>(null);
  const [count, setCount] = useState<number>(0);
  const [teamIncluded, setTeamIncluded] = useState<boolean>(true);
  const [loaded, setLoaded] = useState<boolean>(false);
  const [memberships, setMemberships] = useState<Membership[]>([]);
  const [membershipsLoaded, setMembershipsLoaded] = useState<boolean>(false);
  const [pendingInvites, setPendingInvites] = useState<PendingTeamInvite[]>([]);
  const [pendingInvitesLoaded, setPendingInvitesLoaded] = useState<boolean>(false);
  const [loading, setLoading] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);

  const handleError = (err: unknown): never => {
    const errorMsg = err instanceof Error ? err.message : 'Unknown error';
    setError(errorMsg);
    throw err;
  };

  const applyTeam = (result: TeamGetResult): void => {
    setMembers(result.members);
    setInvites(result.invites);
    setBrands(result.brands);
    setMaxMembers(result.maxMembers);
    setCount(result.count);
    setTeamIncluded(result.teamIncluded !== false);
    setLoaded(true);
  };

  // --- API Methods ---

  const getTeam = useCallback(async (): Promise<TeamGetResult> => {
    try { setError(null); return await teamService.getTeam(); }
    catch (err) { return handleError(err); }
  }, []);

  const inviteEmail = useCallback(async (email: string): Promise<TeamInviteResult> => {
    try {
      setError(null);
      const result = await teamService.inviteEmail(email);
      if (result.sucesso && result.invite) {
        const created = result.invite;
        // Re-inviting a pending address revokes the previous invite (contract).
        setInvites((prev) => [
          created,
          ...prev.map((item): TeamInvite => (
            item.kind === 'email' && item.status === 'pending' && item.inviteId !== created.inviteId
              && (item.email ?? '').toLowerCase() === (created.email ?? '').toLowerCase()
              ? { ...item, status: 'revoked' as const }
              : item
          )).filter((item) => item.inviteId !== created.inviteId),
        ]);
      }
      return result;
    } catch (err) { return handleError(err); }
  }, []);

  const inviteLink = useCallback(async (data: InviteLinkInfo): Promise<InviteLinkResult> => {
    try {
      setError(null);
      const result = await teamService.inviteLink(data);
      if (result.sucesso && result.invite) {
        const created = result.invite;
        setInvites((prev) => [created, ...prev.filter((item) => item.inviteId !== created.inviteId)]);
      }
      return result;
    } catch (err) { return handleError(err); }
  }, []);

  const revokeInvite = useCallback(async (inviteId: number): Promise<TeamStatusResult> => {
    try {
      setError(null);
      const result = await teamService.revokeInvite(inviteId);
      if (result.sucesso) {
        setInvites((prev) => prev.map((item): TeamInvite => (item.inviteId === inviteId ? { ...item, status: 'revoked' } : item)));
      }
      return result;
    } catch (err) { return handleError(err); }
  }, []);

  const removeMember = useCallback(async (memberUserId: number): Promise<TeamStatusResult> => {
    try {
      setError(null);
      const result = await teamService.removeMember(memberUserId);
      if (result.sucesso) {
        setMembers((prev) => prev.filter((item) => item.userId !== memberUserId));
        setCount((prev) => Math.max(0, prev - 1));
      }
      return result;
    } catch (err) { return handleError(err); }
  }, []);

  const setPermissions = useCallback(async (memberUserId: number, writeBrandIds: number[]): Promise<TeamMemberResult> => {
    try {
      setError(null);
      const result = await teamService.setPermissions(memberUserId, writeBrandIds);
      if (result.sucesso && result.member) {
        const saved = result.member;
        setMembers((prev) => prev.map((item) => (item.userId === saved.userId ? saved : item)));
      }
      return result;
    } catch (err) { return handleError(err); }
  }, []);

  const listMemberships = useCallback(async (): Promise<MembershipListResult> => {
    try { setError(null); return await teamService.listMemberships(); }
    catch (err) { return handleError(err); }
  }, []);

  const leave = useCallback(async (ownerUserId: number): Promise<TeamStatusResult> => {
    try {
      setError(null);
      const result = await teamService.leave(ownerUserId);
      if (result.sucesso) {
        setMemberships((prev) => prev.filter((item) => item.ownerUserId !== ownerUserId));
      }
      return result;
    } catch (err) { return handleError(err); }
  }, []);

  const getInvitePreview = useCallback(
    (token: string): Promise<InvitePreviewResult> => teamService.getInvitePreview(token),
    [],
  );

  const acceptInvite = useCallback(async (token: string): Promise<InviteAcceptResult> => {
    try {
      setError(null);
      const result = await teamService.acceptInvite(token);
      // The new team only shows up on the next `loadMemberships`.
      if (result.sucesso) setMembershipsLoaded(false);
      return result;
    } catch (err) { return handleError(err); }
  }, []);

  const acceptPendingInvite = useCallback(async (inviteId: number): Promise<InviteAcceptResult> => {
    try {
      setError(null);
      const result = await teamService.acceptPendingInvite(inviteId);
      if (result.sucesso) {
        setPendingInvites((prev) => prev.filter((item) => item.inviteId !== inviteId));
        setMembershipsLoaded(false);
      }
      return result;
    } catch (err) {
      // Refusals that will never succeed leave the list (PLAN_LIMIT_REACHED may change once the owner upgrades).
      if (err instanceof ApiError && err.code && FINAL_PENDING_CODES.has(err.code)) {
        setPendingInvites((prev) => prev.filter((item) => item.inviteId !== inviteId));
      }
      return handleError(err);
    }
  }, []);

  // --- State Management ---

  /** Hides one pending invite in this provider (the panel notice "Agora não"). */
  const dismissPendingInvite = useCallback((inviteId: number): void => {
    setPendingInvites((prev) => prev.filter((item) => item.inviteId !== inviteId));
  }, []);

  const loadTeam = useCallback(async (): Promise<void> => {
    try {
      setLoading(true);
      setError(null);
      const result = await teamService.getTeam();
      if (!result.sucesso) throw new Error(result.mensagem || 'Failed to load team');
      applyTeam(result);
    } catch (err) { handleError(err); }
    finally { setLoading(false); }
  }, []);

  const loadMemberships = useCallback(async (): Promise<void> => {
    try {
      setLoading(true);
      setError(null);
      const result = await teamService.listMemberships();
      if (!result.sucesso) throw new Error(result.mensagem || 'Failed to load memberships');
      setMemberships(result.teams);
      setMembershipsLoaded(true);
    } catch (err) { handleError(err); }
    finally { setLoading(false); }
  }, []);

  /**
   * Pending e-mail invites of the account (panel notice). Failures never reach `error` nor throw:
   * the notice is optional and must not break the panel.
   */
  const loadPendingInvites = useCallback(async (): Promise<void> => {
    try {
      const result = await teamService.listPendingInvites();
      setPendingInvites(result.sucesso ? result.invites : []);
    } catch {
      setPendingInvites([]);
    } finally {
      setPendingInvitesLoaded(true);
    }
  }, []);

  const clearError = useCallback(() => { setError(null); }, []);

  const value: TeamContextType = {
    members, invites, brands, maxMembers, count, teamIncluded, loaded, memberships, membershipsLoaded, pendingInvites,
    pendingInvitesLoaded, loading, error,
    getTeam, inviteEmail, inviteLink, revokeInvite, removeMember, setPermissions, listMemberships, leave,
    getInvitePreview, acceptInvite, acceptPendingInvite,
    loadTeam, loadMemberships, loadPendingInvites, dismissPendingInvite, clearError,
  };

  return <TeamContext.Provider value={value}>{children}</TeamContext.Provider>;
};

export default TeamContext;
