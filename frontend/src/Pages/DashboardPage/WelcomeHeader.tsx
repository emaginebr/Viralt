import { useEffect, useRef } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faBullhorn, faPlus, faRocket } from '@fortawesome/free-solid-svg-icons';
import { useAuth } from '../../hooks/useAuth';
import { Button, Card, Skeleton } from '../../Components/ui';
import type { DashboardOverview } from '../../types/dashboard';
import { firstName, formatFull } from './dashboardFormat';

export type OverviewStatus = 'loading' | 'ready' | 'error';

export interface WelcomeHeaderProps {
  /** State of the statistics (US4): feeds the contextual subtitle. */
  status: OverviewStatus;
  overview: DashboardOverview | null;
}

/**
 * "Bem-vindo(a), {primeiro nome}" + contextual subtitle (docs/design/dashboard.md §2). Without
 * campaigns the block turns into a highlighted card with the "Crie sua primeira campanha" CTA.
 */
export const WelcomeHeader = ({ status, overview }: WelcomeHeaderProps) => {
  const { t, i18n } = useTranslation();
  const { user } = useAuth();
  const headingRef = useRef<HTMLHeadingElement | null>(null);
  const name = firstName(user?.name);
  const title = name ? t('dashboard.welcome.title', { name }) : t('dashboard.welcome.titleNoName');

  useEffect(() => {
    headingRef.current?.focus({ preventScroll: true });
  }, []);

  const heading = (
    <h1 ref={headingRef} tabIndex={-1} className="font-display text-2xl font-bold text-foreground outline-none lg:text-3xl">
      {title}
    </h1>
  );

  const newCampaign = (size: 'md' | 'lg') => (
    <Button asChild size={size} leftIcon={<FontAwesomeIcon icon={faPlus} aria-hidden="true" />}>
      <Link to="/campaigns/new">{size === 'lg' ? t('dashboard.welcome.createFirst') : t('dashboard.welcome.newCampaign')}</Link>
    </Button>
  );

  const noCampaigns = status === 'ready' && overview !== null && overview.totals.campaigns === 0;

  if (noCampaigns) {
    return (
      <Card className="flex flex-col gap-4 bg-primary-subtle p-6 sm:flex-row sm:items-center sm:justify-between" data-testid="dashboard-welcome">
        <div className="flex items-start gap-4">
          <span aria-hidden="true" className="inline-flex size-12 shrink-0 items-center justify-center rounded-full bg-primary text-xl text-primary-foreground">
            <FontAwesomeIcon icon={faRocket} />
          </span>
          <div>
            {heading}
            <p className="mt-1 text-muted-foreground">{t('dashboard.welcome.empty')}</p>
          </div>
        </div>
        <div className="shrink-0">{newCampaign('lg')}</div>
      </Card>
    );
  }

  let subtitle;
  if (status === 'loading') {
    subtitle = (
      <div className="mt-1 flex flex-wrap items-center gap-2 text-muted-foreground">
        <span>{t('dashboard.welcome.loading')}</span>
        <Skeleton className="h-5 w-64 max-w-full" />
      </div>
    );
  } else if (status === 'ready' && overview) {
    subtitle = (
      <p className="mt-1 text-muted-foreground">
        {t('dashboard.welcome.summary', {
          count: overview.totals.activeCampaigns,
          participants: formatFull(overview.periodParticipants, i18n.language),
          days: overview.days,
        })}
      </p>
    );
  } else {
    subtitle = <p className="mt-1 text-muted-foreground">{t('dashboard.welcome.fallback')}</p>;
  }

  return (
    <div className="flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between" data-testid="dashboard-welcome">
      <div className="min-w-0">
        {heading}
        {subtitle}
      </div>
      <div className="flex flex-wrap gap-3">
        {newCampaign('md')}
        {status === 'ready' && (
          <Button asChild variant="outline" leftIcon={<FontAwesomeIcon icon={faBullhorn} aria-hidden="true" />}>
            <Link to="/campaigns">{t('dashboard.welcome.viewCampaigns')}</Link>
          </Button>
        )}
      </div>
    </div>
  );
};

export default WelcomeHeader;
