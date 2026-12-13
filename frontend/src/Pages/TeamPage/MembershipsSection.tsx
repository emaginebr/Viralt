import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faRightFromBracket } from '@fortawesome/free-solid-svg-icons';
import {
  Alert, Avatar, Badge, Button, Card, CardContent, CardHeader, CardTitle, textLinkClasses, useConfirm,
} from '../../Components/ui';
import { planName } from '../../Components/billing/planFormat';
import { ApiError } from '../../Services/apiHelpers';
import { useTeam } from '../../hooks/useTeam';
import type { Membership } from '../../types/team';
import { formatShortDate, toIsoUtc, toLocale } from './teamFormat';

export interface MembershipsSectionProps {
  memberships: Membership[];
  failed: boolean;
  onRetry: () => void;
  onReload: () => void;
}

/** "Times de que você participa" (docs/design/teams.md §2.7): hidden without memberships. */
const MembershipsSection = ({ memberships, failed, onRetry, onReload }: MembershipsSectionProps) => {
  const { t, i18n } = useTranslation();
  const locale = toLocale(i18n.resolvedLanguage || i18n.language);
  const confirm = useConfirm();
  const { leave } = useTeam();

  if (failed) {
    return (
      <Alert
        variant="danger"
        action={<Button variant="outline" size="sm" onClick={onRetry}>{t('team.retry')}</Button>}
      >
        {t('team.memberships.loadFailed')}
      </Alert>
    );
  }
  if (memberships.length === 0) return null;

  const access = (membership: Membership): string => {
    const count = membership.writeBrandIds.length;
    if (count === 0) return t('team.memberships.readOnly');
    if (count === 1) return t('team.memberships.writeOne');
    return t('team.memberships.writeCount', { count });
  };

  const leaveTeam = async (membership: Membership): Promise<void> => {
    const name = membership.ownerName;
    const accepted = await confirm({
      tone: 'danger',
      title: t('team.memberships.leaveTitle', { name }),
      description: t('team.memberships.leaveText'),
      confirmLabel: t('team.memberships.leave'),
      cancelLabel: t('team.members.cancel'),
    });
    if (!accepted) return;
    try {
      const result = await leave(membership.ownerUserId);
      if (!result.sucesso) {
        toast.error(t('team.errors.generic'));
        return;
      }
      toast.success(t('team.memberships.left', { name }));
      window.setTimeout(() => { document.getElementById('team-memberships-title')?.focus(); }, 0);
    } catch (err) {
      if (err instanceof ApiError && err.code === 'MEMBER_NOT_FOUND') {
        toast.error(t('team.errors.MEMBER_NOT_FOUND'));
        onReload();
        return;
      }
      toast.error(t('team.errors.generic'));
    }
  };

  return (
    <Card as="section" aria-labelledby="team-memberships-title">
      <CardHeader>
        <CardTitle id="team-memberships-title" tabIndex={-1} className="focus:outline-none">
          {t('team.memberships.title')}
        </CardTitle>
      </CardHeader>
      <CardContent>
        <ul role="list" className="divide-y divide-border">
          {memberships.map((membership) => (
            <li key={membership.ownerUserId} className="flex flex-wrap items-center gap-3 py-3">
              <Avatar name={membership.ownerName} size="sm" />
              <div className="flex min-w-0 flex-1 flex-col">
                <span className="flex flex-wrap items-center gap-2">
                  <span className="break-words font-medium">{t('team.memberships.teamOf', { name: membership.ownerName })}</span>
                  {membership.ownerPlan && (
                    <Badge variant="neutral">{t('team.memberships.ownerPlan', { plan: planName(t, membership.ownerPlan) })}</Badge>
                  )}
                  {membership.suspended && (
                    <Badge variant="warning">{t('team.memberships.suspended')}</Badge>
                  )}
                </span>
                {membership.suspended && (
                  <span className="text-sm text-foreground">
                    {t('team.memberships.suspendedText', { name: membership.ownerName })}
                  </span>
                )}
                <span className="text-sm text-muted-foreground">
                  {t('team.memberships.since')}{' '}
                  <time dateTime={toIsoUtc(membership.joinedAt)}>{formatShortDate(membership.joinedAt, locale)}</time>
                  {' · '}
                  {access(membership)}
                </span>
                {!membership.suspended && (
                  <Link to="/brands" className={textLinkClasses}>{t('team.memberships.viewBrands')}</Link>
                )}
              </div>
              <Button
                variant="outline"
                size="sm"
                aria-label={t('team.memberships.leaveLabel', { name: membership.ownerName })}
                leftIcon={<FontAwesomeIcon icon={faRightFromBracket} aria-hidden="true" />}
                onClick={() => { void leaveTeam(membership); }}
              >
                {t('team.memberships.leave')}
              </Button>
            </li>
          ))}
        </ul>
      </CardContent>
    </Card>
  );
};

export default MembershipsSection;
