import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faBan, faEnvelope, faLink } from '@fortawesome/free-solid-svg-icons';
import {
  Badge, Button, Card, CardContent, CardDescription, CardHeader, CardTitle, Table, useConfirm,
  type BadgeVariant, type TableColumn,
} from '../../Components/ui';
import { ApiError } from '../../Services/apiHelpers';
import { useTeam } from '../../hooks/useTeam';
import type { TeamInvite, TeamInviteStatus } from '../../types/team';
import { formatShortDateTime, sortInvites, toIsoUtc, toLocale } from './teamFormat';

const STATUS_VARIANT: Record<TeamInviteStatus, BadgeVariant> = {
  pending: 'info',
  accepted: 'success',
  expired: 'neutral',
  revoked: 'danger',
};

/** Id of the focusable label of an invite (focus after a new invite / revocation). */
export const inviteLabelId = (inviteId: number, place: 'row' | 'card'): string => `team-invite-${place}-${inviteId}`;

export interface InvitesSectionProps {
  invites: TeamInvite[];
  /** Hidden while the team is loading or failed (the members card shows the state). */
  ready: boolean;
  onReload: () => void;
}

/** "Convites" card (docs/design/teams.md §2.6): table ≥ md, cards < md; revoke pending ones. */
const InvitesSection = ({ invites, ready, onReload }: InvitesSectionProps) => {
  const { t, i18n } = useTranslation();
  const locale = toLocale(i18n.resolvedLanguage || i18n.language);
  const confirm = useConfirm();
  const { revokeInvite } = useTeam();

  if (!ready) return null;

  const rows = sortInvites(invites);

  const revoke = async (invite: TeamInvite): Promise<void> => {
    const accepted = await confirm({
      tone: 'danger',
      title: t('team.invites.revokeTitle'),
      description: t('team.invites.revokeText'),
      confirmLabel: t('team.invites.revokeConfirm'),
      cancelLabel: t('team.members.cancel'),
    });
    if (!accepted) return;
    try {
      const result = await revokeInvite(invite.inviteId);
      if (!result.sucesso) {
        toast.error(t('team.errors.generic'));
        return;
      }
      toast.success(t('team.invites.revoked'));
    } catch (err) {
      if (err instanceof ApiError && err.code === 'INVITE_NOT_FOUND') {
        toast.error(t('team.errors.INVITE_NOT_FOUND'));
        onReload();
        return;
      }
      toast.error(t('team.errors.generic'));
    }
  };

  const label = (invite: TeamInvite, place: 'row' | 'card'): ReactNode => (
    <span id={inviteLabelId(invite.inviteId, place)} tabIndex={-1} className="flex min-w-0 items-start gap-2 focus:outline-none">
      <FontAwesomeIcon icon={invite.kind === 'email' ? faEnvelope : faLink} className="mt-1 text-muted-foreground" aria-hidden="true" />
      {invite.kind === 'email' ? (
        <span className="break-all">{invite.email}</span>
      ) : (
        <span className="flex flex-col">
          <code className="font-mono text-sm">{`${invite.tokenPrefix}…`}</code>
          <span className="text-xs font-normal text-muted-foreground">{t('team.invites.linkKind')}</span>
        </span>
      )}
    </span>
  );

  const status = (invite: TeamInvite): ReactNode => (
    <Badge variant={STATUS_VARIANT[invite.status]}>{t(`team.invites.status.${invite.status}`)}</Badge>
  );

  const expires = (invite: TeamInvite): ReactNode => {
    const date = formatShortDateTime(invite.expiresAt, locale);
    return invite.status === 'expired' ? (
      <span className="text-muted-foreground">{t('team.invites.expiredOn', { date })}</span>
    ) : (
      <time dateTime={toIsoUtc(invite.expiresAt)}>{date}</time>
    );
  };

  const uses = (invite: TeamInvite): ReactNode => {
    if (invite.kind === 'email') {
      return <span aria-label={t('team.invites.notApplicable')}>—</span>;
    }
    return (
      <span className="tabular-nums">
        {invite.maxUses === null
          ? t('team.invites.usesUnlimited', { used: invite.useCount })
          : t('team.invites.uses', { used: invite.useCount, max: invite.maxUses })}
      </span>
    );
  };

  const revokeButton = (invite: TeamInvite, fullWidth: boolean): ReactNode =>
    invite.status === 'pending' ? (
      <Button
        variant="ghost"
        size="sm"
        fullWidth={fullWidth}
        aria-label={invite.kind === 'email'
          ? t('team.invites.revokeEmailLabel', { email: invite.email ?? '' })
          : t('team.invites.revokeLinkLabel', { prefix: invite.tokenPrefix })}
        leftIcon={<FontAwesomeIcon icon={faBan} aria-hidden="true" />}
        onClick={() => { void revoke(invite); }}
      >
        {t('team.invites.revoke')}
      </Button>
    ) : null;

  const columns: TableColumn<TeamInvite>[] = [
    { key: 'invite', header: t('team.invites.colInvite'), rowHeader: true, accessor: (invite) => label(invite, 'row') },
    { key: 'status', header: t('team.invites.colStatus'), accessor: status },
    { key: 'expires', header: t('team.invites.colExpires'), accessor: expires },
    { key: 'uses', header: t('team.invites.colUses'), accessor: uses },
    {
      key: 'actions',
      header: <span className="sr-only">{t('team.invites.colActions')}</span>,
      actions: true,
      accessor: (invite) => revokeButton(invite, false),
    },
  ];

  return (
    <Card as="section" aria-labelledby="team-invites-title">
      <CardHeader className="flex-col gap-1">
        <CardTitle id="team-invites-title">
          {t('team.invites.title')}
          <span className="ml-2 tabular-nums text-muted-foreground">({rows.length})</span>
        </CardTitle>
        <CardDescription>{t('team.invites.description')}</CardDescription>
      </CardHeader>
      <CardContent>
        {rows.length === 0 ? (
          <p className="text-sm text-muted-foreground">{t('team.invites.empty')}</p>
        ) : (
          <>
            <div className="hidden md:block">
              <Table columns={columns} rows={rows} caption={t('team.invites.caption')} rowKey={(invite) => invite.inviteId} />
            </div>
            <ul className="flex flex-col gap-3 md:hidden" aria-label={t('team.invites.caption')}>
              {rows.map((invite) => (
                <li key={invite.inviteId}>
                  <Card className="flex flex-col gap-3 p-4">
                    <div className="flex flex-wrap items-start justify-between gap-2">
                      <div className="min-w-0 font-semibold">{label(invite, 'card')}</div>
                      {status(invite)}
                    </div>
                    <dl className="grid grid-cols-[auto_1fr] gap-x-4 gap-y-1 text-sm">
                      <dt className="text-muted-foreground">{t('team.invites.colExpires')}</dt>
                      <dd>{expires(invite)}</dd>
                      <dt className="text-muted-foreground">{t('team.invites.colUses')}</dt>
                      <dd>{uses(invite)}</dd>
                    </dl>
                    {revokeButton(invite, true)}
                  </Card>
                </li>
              ))}
            </ul>
          </>
        )}
      </CardContent>
    </Card>
  );
};

export default InvitesSection;
