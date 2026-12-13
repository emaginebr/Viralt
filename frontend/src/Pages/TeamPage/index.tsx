import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faEnvelope, faLink, faUserGroup } from '@fortawesome/free-solid-svg-icons';
import { Alert, Button, Card, CardContent, PageContainer, PageHeader, Skeleton } from '../../Components/ui';
import { PLAN_PAGE_URL, usePlanLimitToast } from '../../Components/PlanLimitNotice';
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
 *
 * Feature 017 (docs/design/pricing.md §5.3): the team depends on the plan, there is no member limit.
 * Without team in the plan (`teamIncluded = false`) the invites disappear: no members → empty state
 * with "Ver planos"; members kept from a paid plan → warning (they stay listed and can be removed).
 */
const TeamPage = () => {
  const { t } = useTranslation();
  const {
    members, invites, brands, teamIncluded, memberships,
    loadTeam, loadMemberships,
  } = useTeam();
  const showPlanLimitToast = usePlanLimitToast();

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
  const planBlocksTeam = ready && !teamIncluded;
  const memberCount = members.length;
  const pendingEmails = invites
    .filter((invite) => invite.kind === 'email' && invite.status === 'pending' && invite.email)
    .map((invite) => (invite.email ?? '').toLowerCase());

  const focusInvite = (invite: TeamInvite): void => {
    window.setTimeout(() => {
      document.getElementById(inviteLabelId(invite.inviteId, isDesktop() ? 'row' : 'card'))?.focus();
    }, 0);
  };

  /** 403 PLAN_LIMIT_REACHED (limit: team) while a modal was open: toast + reload (plan changed). */
  const handlePlanLimit = (error: unknown): void => {
    showPlanLimitToast(error);
    void reloadTeam();
  };

  const inviteButtons = (fullWidthMobile: boolean) => {
    if (planBlocksTeam) return null;
    const classes = fullWidthMobile ? 'w-full sm:w-auto' : undefined;
    return (
      <>
        <Button
          variant="primary"
          leftIcon={<FontAwesomeIcon icon={faEnvelope} aria-hidden="true" />}
          className={classes}
          onClick={() => { setEmailOpen(true); }}
        >
          {t('team.inviteEmail.open')}
        </Button>
        <Button
          variant="outline"
          leftIcon={<FontAwesomeIcon icon={faLink} aria-hidden="true" />}
          className={classes}
          onClick={() => { setLinkOpen(true); }}
        >
          {t('team.inviteLink.open')}
        </Button>
      </>
    );
  };

  const usage = !ready ? (
    teamState === 'loading' ? <Skeleton className="h-6 w-28" /> : null
  ) : planBlocksTeam ? null : (
    <p id="team-usage" className="text-sm text-muted-foreground">
      <span className="tabular-nums">
        {t('team.usageCount', { count: memberCount })}
      </span>
    </p>
  );

  const seePlans = (
    <Button asChild size="sm" variant="primary">
      <Link to={PLAN_PAGE_URL}>{t('planLimit.seePlans')}</Link>
    </Button>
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

      {planBlocksTeam && memberCount === 0 ? (
        <Card>
          <CardContent className="flex flex-col items-center gap-4 py-10 text-center">
            <span className="flex size-14 items-center justify-center rounded-full bg-muted text-muted-foreground">
              <FontAwesomeIcon icon={faUserGroup} className="text-xl" aria-hidden="true" />
            </span>
            <h2 className="font-display text-xl font-semibold">{t('team.plan.emptyTitle')}</h2>
            <p className="max-w-md text-sm text-muted-foreground">{t('team.plan.emptyText')}</p>
            <Button asChild variant="primary">
              <Link to={PLAN_PAGE_URL}>{t('planLimit.seePlans')}</Link>
            </Button>
          </CardContent>
        </Card>
      ) : (
        <>
          {planBlocksTeam && (
            <Alert id="team-plan-note" variant="warning" title={t('team.plan.suspendedTitle', { count: memberCount })} action={seePlans}>
              {t('team.plan.suspendedText')}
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

          {!planBlocksTeam && (
            <InvitesSection invites={invites} ready={ready} onReload={() => { void reloadTeam(); }} />
          )}
        </>
      )}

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
        onPlanLimit={(error) => {
          setEmailOpen(false);
          handlePlanLimit(error);
        }}
      />
      <InviteLinkModal
        open={linkOpen}
        onClose={(created) => {
          setLinkOpen(false);
          if (created) void reloadTeam();
        }}
        onPlanLimit={(error) => {
          setLinkOpen(false);
          handlePlanLimit(error);
        }}
      />
    </PageContainer>
  );
};

export default TeamPage;
