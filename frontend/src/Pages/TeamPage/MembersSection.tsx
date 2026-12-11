import { useState, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faPen, faUserGroup, faUserMinus } from '@fortawesome/free-solid-svg-icons';
import {
  Alert, Avatar, Button, Card, CardContent, CardDescription, CardHeader, CardTitle, Skeleton, SkeletonGroup, useConfirm,
} from '../../Components/ui';
import { ApiError } from '../../Services/apiHelpers';
import { useTeam } from '../../hooks/useTeam';
import type { TeamBrand, TeamMember } from '../../types/team';
import BrandPermissionMatrix from './BrandPermissionMatrix';
import {
  formatShortDate, memberNameId, permissionsButtonId, permissionsPanelId, sameIds, toIsoUtc, toLocale,
} from './teamFormat';

export interface MembersSectionProps {
  members: TeamMember[];
  brands: TeamBrand[];
  loading: boolean;
  failed: boolean;
  onRetry: () => void;
  /** Reloads the team after a refusal that means the list is stale. */
  onReload: () => void;
  /** Invite buttons of the empty state (same as the header). */
  inviteActions: ReactNode;
}

const HEADING_ID = 'team-members-title';

/**
 * "Membros" card (docs/design/teams.md §2.5): one row per member (name, e-mail, since, write
 * summary) with "Permissões" (brand matrix below the row, one open at a time) and "Remover".
 * The same list adapts from cards (< md) to table-like rows (≥ md).
 */
const MembersSection = ({ members, brands, loading, failed, onRetry, onReload, inviteActions }: MembersSectionProps) => {
  const { t, i18n } = useTranslation();
  const locale = toLocale(i18n.resolvedLanguage || i18n.language);
  const confirm = useConfirm();
  const { setPermissions, removeMember } = useTeam();

  const [openId, setOpenId] = useState<number | null>(null);
  const [draft, setDraft] = useState<number[]>([]);
  const [saving, setSaving] = useState(false);

  const openMember = members.find((member) => member.userId === openId) ?? null;
  const dirty = !!openMember && !sameIds(openMember.writeBrandIds, draft);

  const focusLater = (id: string): void => {
    window.setTimeout(() => { document.getElementById(id)?.focus(); }, 0);
  };

  /** True when the open matrix can be left (no change, or the change was discarded). */
  const canLeave = async (): Promise<boolean> => {
    if (!openMember || !dirty) return true;
    return confirm({
      title: t('team.members.discardTitle', { name: openMember.name }),
      confirmLabel: t('team.members.discard'),
      cancelLabel: t('team.members.keepEditing'),
    });
  };

  const togglePermissions = async (member: TeamMember): Promise<void> => {
    if (openId === member.userId) {
      if (!(await canLeave())) return;
      setOpenId(null);
      return;
    }
    if (!(await canLeave())) return;
    setOpenId(member.userId);
    setDraft(member.writeBrandIds.filter((id) => brands.some((brand) => brand.brandId === id)));
  };

  const cancelPermissions = async (): Promise<void> => {
    const member = openMember;
    if (!(await canLeave())) return;
    setOpenId(null);
    if (member) focusLater(permissionsButtonId(member.userId));
  };

  const refusal = (err: unknown): void => {
    const code = err instanceof ApiError ? err.code : null;
    if (code === 'MEMBER_NOT_FOUND' || code === 'BRAND_NOT_FOUND') {
      toast.error(t(`team.errors.${code}`));
      setOpenId(null);
      onReload();
      return;
    }
    toast.error(t('team.errors.generic'));
  };

  const savePermissions = async (): Promise<void> => {
    if (!openMember || saving) return;
    const member = openMember;
    setSaving(true);
    try {
      const result = await setPermissions(member.userId, draft);
      if (!result.sucesso) {
        toast.error(t('team.errors.generic'));
        return;
      }
      toast.success(t('team.members.saved', { name: member.name }));
      setOpenId(null);
      focusLater(permissionsButtonId(member.userId));
    } catch (err) {
      refusal(err);
    } finally {
      setSaving(false);
    }
  };

  const remove = async (member: TeamMember): Promise<void> => {
    const accepted = await confirm({
      tone: 'danger',
      title: t('team.members.removeTitle', { name: member.name }),
      description: t('team.members.removeText', { name: member.name }),
      confirmLabel: t('team.members.removeConfirm'),
      cancelLabel: t('team.members.cancel'),
    });
    if (!accepted) return;
    const index = members.findIndex((item) => item.userId === member.userId);
    const next = members[index + 1] ?? members[index - 1] ?? null;
    try {
      const result = await removeMember(member.userId);
      if (!result.sucesso) {
        toast.error(t('team.errors.generic'));
        return;
      }
      if (openId === member.userId) setOpenId(null);
      toast.success(t('team.members.removed', { name: member.name }));
      if (next) focusLater(memberNameId(next.userId));
      else focusLater(HEADING_ID);
    } catch (err) {
      refusal(err);
    }
  };

  const writeSummary = (member: TeamMember): string => {
    const count = member.writeBrandIds.filter((id) => brands.some((brand) => brand.brandId === id)).length;
    if (count === 0) return t('team.members.writeNone');
    if (brands.length > 0 && count >= brands.length) return t('team.members.writeAll');
    return t('team.members.writeSome', { count, total: brands.length });
  };

  let body: ReactNode;
  if (failed && !loading) {
    body = (
      <Alert
        variant="danger"
        action={<Button variant="outline" size="sm" onClick={onRetry}>{t('team.retry')}</Button>}
      >
        {t('team.loadFailed')}
      </Alert>
    );
  } else if (loading) {
    body = (
      <SkeletonGroup className="flex flex-col gap-3" label={t('shared.loading')}>
        <Skeleton className="h-14 w-full" />
        <Skeleton className="h-14 w-full" />
        <Skeleton className="h-14 w-full" />
      </SkeletonGroup>
    );
  } else if (members.length === 0) {
    body = (
      <div className="flex flex-col items-center gap-3 py-8 text-center">
        <FontAwesomeIcon icon={faUserGroup} className="text-4xl text-muted-foreground" aria-hidden="true" />
        <h3 className="font-display text-lg font-semibold">{t('team.members.emptyTitle')}</h3>
        <p className="max-w-md text-sm text-muted-foreground">{t('team.members.emptyText')}</p>
        <div className="flex flex-wrap justify-center gap-2">{inviteActions}</div>
      </div>
    );
  } else {
    body = (
      <ul role="list" aria-label={t('team.members.listLabel')} className="flex flex-col divide-y divide-border rounded-lg border border-border">
        {members.map((member) => {
          const open = openId === member.userId;
          return (
            <li key={member.userId} className="flex flex-col gap-4 p-4">
              <div className="flex flex-col gap-3 md:grid md:grid-cols-[minmax(0,2fr)_8rem_minmax(0,1.5fr)_auto] md:items-center md:gap-4">
                <div className="flex min-w-0 items-center gap-3">
                  <Avatar name={member.name} size="sm" />
                  <div className="flex min-w-0 flex-col">
                    <h3
                      id={memberNameId(member.userId)}
                      tabIndex={-1}
                      className="break-words font-sans text-base font-medium focus:outline-none"
                    >
                      {member.name}
                    </h3>
                    <span className="break-all text-sm text-muted-foreground">{member.email}</span>
                  </div>
                </div>
                <p className="text-sm text-muted-foreground">
                  {t('team.members.since')}{' '}
                  <time dateTime={toIsoUtc(member.joinedAt)}>{formatShortDate(member.joinedAt, locale)}</time>
                </p>
                <div className="flex flex-wrap items-center gap-2">
                  <span className="text-sm">
                    <span className="sr-only">{t('team.members.colWrite')}: </span>
                    {writeSummary(member)}
                  </span>
                  <Button
                    id={permissionsButtonId(member.userId)}
                    variant="outline"
                    size="sm"
                    aria-expanded={open}
                    aria-controls={permissionsPanelId(member.userId)}
                    aria-label={t('team.members.permissionsLabel', { name: member.name })}
                    leftIcon={<FontAwesomeIcon icon={faPen} aria-hidden="true" />}
                    onClick={() => { void togglePermissions(member); }}
                  >
                    {t('team.members.permissions')}
                  </Button>
                </div>
                <div className="flex md:justify-end">
                  <Button
                    variant="outline"
                    size="sm"
                    aria-label={t('team.members.removeLabel', { name: member.name })}
                    leftIcon={<FontAwesomeIcon icon={faUserMinus} aria-hidden="true" />}
                    onClick={() => { void remove(member); }}
                  >
                    {t('team.members.remove')}
                  </Button>
                </div>
              </div>
              <div id={permissionsPanelId(member.userId)} hidden={!open} className="rounded-md bg-surface-2 p-4">
                {open && (
                  <BrandPermissionMatrix
                    memberName={member.name}
                    memberUserId={member.userId}
                    brands={brands}
                    selected={draft}
                    dirty={dirty}
                    saving={saving}
                    onChange={setDraft}
                    onSave={() => { void savePermissions(); }}
                    onCancel={() => { void cancelPermissions(); }}
                  />
                )}
              </div>
            </li>
          );
        })}
      </ul>
    );
  }

  return (
    <Card as="section" aria-labelledby={HEADING_ID}>
      <CardHeader className="flex-col gap-1">
        <CardTitle id={HEADING_ID} tabIndex={-1} className="focus:outline-none">
          {t('team.members.title')}
          {!loading && !failed && <span className="ml-2 tabular-nums text-muted-foreground">({members.length})</span>}
        </CardTitle>
        <CardDescription>{t('team.members.description')}</CardDescription>
      </CardHeader>
      <CardContent>{body}</CardContent>
    </Card>
  );
};

export default MembersSection;
