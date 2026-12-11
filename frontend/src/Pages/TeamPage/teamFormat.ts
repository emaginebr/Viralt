import { parseUtcDate } from '../../Services/apiHelpers';
import type { TeamInvite } from '../../types/team';

export { toLocale, toIsoUtc } from '../AccessTokenPage/accessTokenFormat';

/** `dd/MM/yyyy` (pt) in the active language; API dates without zone are UTC. */
export const formatShortDate = (value: string | Date, locale: string): string => {
  const time = typeof value === 'string' ? parseUtcDate(value) : value.getTime();
  if (Number.isNaN(time)) return '';
  return new Intl.DateTimeFormat(locale, { dateStyle: 'short' }).format(new Date(time));
};

/** `dd/MM/yyyy HH:mm` (pt) in the active language. */
export const formatShortDateTime = (value: string | Date, locale: string): string => {
  const time = typeof value === 'string' ? parseUtcDate(value) : value.getTime();
  if (Number.isNaN(time)) return '';
  return new Intl.DateTimeFormat(locale, { dateStyle: 'short', timeStyle: 'short' }).format(new Date(time));
};

/** Pending invites first, then the others; most recent first inside each group (design §2.6). */
export const sortInvites = (invites: readonly TeamInvite[]): TeamInvite[] =>
  [...invites].sort((a, b) => {
    const pendingA = a.status === 'pending' ? 0 : 1;
    const pendingB = b.status === 'pending' ? 0 : 1;
    if (pendingA !== pendingB) return pendingA - pendingB;
    return (parseUtcDate(b.createdAt) || 0) - (parseUtcDate(a.createdAt) || 0);
  });

/** Same set of brand ids, whatever the order. */
export const sameIds = (a: readonly number[], b: readonly number[]): boolean => {
  if (a.length !== b.length) return false;
  const set = new Set(a);
  return b.every((id) => set.has(id));
};

/** Simple e-mail check (the API validates again). */
export const EMAIL_FORMAT = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

/** Validity options of the link invite (days). */
export const LINK_DAY_OPTIONS = [1, 3, 7, 14, 30] as const;

/** Id of the focusable name of a member (focus after removals). */
export const memberNameId = (userId: number): string => `team-member-${userId}`;
/** Id of the "Permissões" button of a member. */
export const permissionsButtonId = (userId: number): string => `team-perm-btn-${userId}`;
/** Id of the permission panel of a member. */
export const permissionsPanelId = (userId: number): string => `team-perm-${userId}`;
