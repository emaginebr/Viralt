import { useCallback, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faEnvelope, faLink } from '@fortawesome/free-solid-svg-icons';
import { Alert, Button, PageContainer, PageHeader, Skeleton, cn } from '../../Components/ui';
import { useTeam } from '../../hooks/useTeam';
import type { TeamInvite } from '../../types/team';
import MembersSection from './MembersSection';
import InvitesSection, { inviteLabelId } from './InvitesSection';
import MembershipsSection from './MembershipsSection';
import InviteEmailModal from './InviteEmailModal';
import InviteLinkModal from './InviteLinkModal';

type LoadState = 'loading' | 'ready' | 'failed';

const isDesktop = (): boolean =>
  typeof window !== 'undefined'
  && typeof window.matchMedia === 'function'
  && window.matchMedia('(min-width: 768px)').matches;

/**
 * `/team` (feature 016, docs/design/teams.md §2): the organizer's team — members with the brand
 * write matrix, invites (e-mail and link) and the teams the organizer is a member of. The team and
 * the memberships load in parallel; a failure of one does not hide the other.
 */
const TeamPage = () => {
  const { t } = useTranslation();
  const {
    members, invites, brands, maxMembers, count, memberships,
    loadTeam, loadMemberships,
  } = useTeam();

  const [teamState, setTeamState] = useState<LoadState>('loading');
  const [membershipsFailed, setMembershipsFailed] = useState(false);
  const [emailOpen, setEmailOpen] = useState(false);
  const [linkOpen, setLinkOpen] = useState(false);

  const reloadTeam = useCallback(async (): Promise<void> => {
    setTeamState((prev) => (prev === 'ready' ? prev : 'loading'));
    try {
      await loadTeam();
      setTeamState('ready');
    } catch {
      setTeamState('failed');
    }
  }, [loadTeam]);

  const reloadMemberships = useCallback(async (): Promise<void> => {
    setMembershipsFailed(false);
    try {
      await loadMemberships();
    } catch {
      setMembershipsFailed(true);
    }
  }, [loadMemberships]);

  useEffect(() => {
    void reloadTeam();
    void reloadMemberships();
  }, [reloadTeam, reloadMemberships]);

  useEffect(() => {
    const site = import.meta.env.VITE_WEBSITE_NAME || 'Viralt';
    document.title = `${t('team.pageTitle')} | ${site}`;
  }, [t]);

  const ready = teamState === 'ready';
  const limitReached = ready && count >= maxMembers;
  const pendingEmails = invites
    .filter((invite) => invite.kind === 'email' && invite.status === 'pending' && invite.email)
    .map((invite) => (invite.email ?? '').toLowerCase());

  const focusInvite = (invite: TeamInvite): void => {
    window.setTimeout(() => {
      document.getElementById(inviteLabelId(invite.inviteId, isDesktop() ? 'row' : 'card'))?.focus();
    }, 0);
  };

  const inviteButtons = (fullWidthMobile: boolean) => {
    // At the limit the buttons stay focusable (aria-disabled) and point to the explanation.
    const limitProps = {
      'aria-disabled': limitReached || undefined,
      'aria-describedby': limitReached ? 'team-limit-note' : undefined,
    };
    const classes = cn(fullWidthMobile && 'w-full sm:w-auto', limitReached && 'cursor-not-allowed opacity-50');
    return (
      <>
        <Button
          variant="primary"
          leftIcon={<FontAwesomeIcon icon={faEnvelope} aria-hidden="true" />}
          {...limitProps}
          className={classes}
          onClick={() => { if (!limitReached) setEmailOpen(true); }}
        >
          {t('team.inviteEmail.open')}
        </Button>
        <Button
          variant="outline"
          leftIcon={<FontAwesomeIcon icon={faLink} aria-hidden="true" />}
          {...limitProps}
          className={classes}
          onClick={() => { if (!limitReached) setLinkOpen(true); }}
        >
          {t('team.inviteLink.open')}
        </Button>
      </>
    );
  };

  const usage = !ready ? (
    teamState === 'loading' ? <Skeleton className="h-6 w-28" /> : null
  ) : (
    <p id="team-usage" className="flex items-center gap-2 text-sm text-muted-foreground">
      <span className="tabular-nums">
        <span className="font-semibold text-foreground">{count}</span>/{maxMembers} {t('team.usageMembers')}
      </span>
      <span aria-hidden="true" className="h-1.5 w-20 overflow-hidden rounded-full bg-muted">
        <span
          className={cn('block h-full rounded-full', limitReached ? 'bg-warning' : 'bg-secondary')}
          style={{ width: `${Math.min(100, maxMembers > 0 ? (count / maxMembers) * 100 : 0)}%` }}
        />
      </span>
    </p>
  );

  return (
    <PageContainer className="flex flex-col gap-8">
      <PageHeader
        title={t('team.title')}
        description={t('team.subtitle')}
        actions={
          <div className="flex w-full flex-wrap items-center gap-3 sm:w-auto">
            {usage}
            {teamState !== 'failed' && inviteButtons(true)}
          </div>
        }
      />

      {limitReached && (
        <Alert id="team-limit-note" variant="warning" title={t('team.limitTitle', { max: maxMembers })}>
          {t('team.limitText')}
        </Alert>
      )}

      <MembersSection
        members={members}
        brands={brands}
        loading={teamState === 'loading'}
        failed={teamState === 'failed'}
        onRetry={() => { void reloadTeam(); }}
        onReload={() => { void reloadTeam(); }}
        inviteActions={inviteButtons(false)}
      />

      <InvitesSection invites={invites} ready={ready} onReload={() => { void reloadTeam(); }} />

      <MembershipsSection
        memberships={memberships}
        failed={membershipsFailed}
        onRetry={() => { void reloadMemberships(); }}
        onReload={() => { void reloadMemberships(); }}
      />

      <InviteEmailModal
        open={emailOpen}
        pendingEmails={pendingEmails}
        onClose={() => { setEmailOpen(false); }}
        onSent={focusInvite}
        onTeamFull={() => { void reloadTeam(); }}
      />
      <InviteLinkModal
        open={linkOpen}
        onClose={(created) => {
          setLinkOpen(false);
          if (created) void reloadTeam();
        }}
        onTeamFull={() => { void reloadTeam(); }}
      />
    </PageContainer>
  );
};

export default TeamPage;
