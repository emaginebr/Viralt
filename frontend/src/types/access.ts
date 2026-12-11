/** Access Types — role of the signed-in user on a brand/campaign (feature 016, data-model "Acesso") */

/** Role on a brand: the owner, a team member with write permission, or a read-only member. */
export type AccessRole = 'owner' | 'writer' | 'reader';

/** `access` of `api/Brand/list|get`, `api/Campaign/get` and GraphQL admin (Viralt.DTO AccessInfo). */
export interface AccessInfo {
  role: AccessRole;
  /** True for `owner` and `writer`. */
  canWrite: boolean;
  /** True for `owner` and `writer` (participants' personal data, exports). */
  canViewPersonalData: boolean;
}

/** `owner` of a brand/campaign of a team (Viralt.DTO OwnerInfo). */
export interface OwnerInfo {
  userId: number;
  name: string;
}

/** Codes of the access refusals (403). */
export type AccessErrorCode = 'ACCESS_WRITE_REQUIRED' | 'ACCESS_OWNER_REQUIRED' | 'EMAIL_NOT_CONFIRMED';

const ACCESS_ROLES: readonly AccessRole[] = ['owner', 'writer', 'reader'];

/**
 * Normalizes an `access` of the API. Missing/unknown → full owner access (data saved before feature
 * 016 only ever belonged to the signed-in user).
 */
export const toAccessInfo = (value: Partial<AccessInfo> | null | undefined): AccessInfo => {
  // GraphQL enums may come in upper case ("READER").
  const raw = typeof value?.role === 'string' ? (value.role.toLowerCase() as AccessRole) : null;
  const role: AccessRole = raw && ACCESS_ROLES.includes(raw) ? raw : 'owner';
  const writable = role !== 'reader';
  return {
    role,
    canWrite: typeof value?.canWrite === 'boolean' ? value.canWrite : writable,
    canViewPersonalData: typeof value?.canViewPersonalData === 'boolean' ? value.canViewPersonalData : writable,
  };
};

/** Anything that may carry `owner`/`access` (brand, campaign). */
export interface AccessCarrier {
  owner?: OwnerInfo | null;
  access?: Partial<AccessInfo> | null;
}

/** Access of a brand/campaign; missing = owner (data of the signed-in user, compatible). */
export const accessOf = (item: AccessCarrier | null | undefined): AccessInfo => toAccessInfo(item?.access);

/** True when the item belongs to another user's team (shows the "Time de {dono}" badge). */
export const isTeamItem = (item: AccessCarrier | null | undefined, currentUserId: number | null | undefined): boolean => {
  const owner = item?.owner;
  if (!owner || typeof owner.userId !== 'number' || currentUserId == null) return accessOf(item).role !== 'owner';
  return owner.userId !== currentUserId;
};

/** True when the user owns the item (only the owner deletes a brand or manages the team). */
export const isOwnItem = (item: AccessCarrier | null | undefined, currentUserId: number | null | undefined): boolean =>
  !isTeamItem(item, currentUserId) && accessOf(item).role === 'owner';

/** Items of one team owner. */
export interface OwnerGroup<T> {
  owner: OwnerInfo;
  items: T[];
}

/**
 * Splits brands/campaigns into the user's own items and one group per other owner (alphabetical by
 * owner name), keeping the order inside each group. Items without `owner` are the user's own.
 */
export const groupByOwner = <T extends AccessCarrier>(
  items: T[],
  currentUserId: number | null | undefined,
): { own: T[]; teams: OwnerGroup<T>[] } => {
  const own: T[] = [];
  const groups = new Map<number, OwnerGroup<T>>();
  items.forEach((item) => {
    const owner = item.owner;
    if (!owner || typeof owner.userId !== 'number' || !isTeamItem(item, currentUserId)) {
      own.push(item);
      return;
    }
    const group = groups.get(owner.userId);
    if (group) group.items.push(item);
    else groups.set(owner.userId, { owner, items: [item] });
  });
  const teams = [...groups.values()].sort((a, b) => a.owner.name.localeCompare(b.owner.name));
  return { own, teams };
};

/** Normalizes an `owner` of the API, or null when missing. */
export const toOwnerInfo = (value: Partial<OwnerInfo> | null | undefined): OwnerInfo | null => {
  if (!value || typeof value.userId !== 'number') return null;
  return { userId: value.userId, name: value.name ?? '' };
};
