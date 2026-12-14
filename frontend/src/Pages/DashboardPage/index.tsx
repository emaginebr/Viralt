import { useCallback, useEffect, useMemo, useState, type ReactNode } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faBullhorn, faChevronRight, faPlus, faRotateRight, type IconDefinition } from '@fortawesome/free-solid-svg-icons';
import { useBilling } from '../../hooks/useBilling';
import { dashboardService } from '../../Services/dashboardService';
import { DASHBOARD_PERIODS, type DashboardOverview, type DashboardPeriod } from '../../types/dashboard';
import { Alert, Button, Card, PageContainer, Skeleton, SkeletonGroup, Spinner, cn, focusRing } from '../../Components/ui';
import WelcomeHeader from './WelcomeHeader';
import BillingAlert from './BillingAlert';
import PlanSummaryCard from './PlanSummaryCard';
import PlanLimitsCard from './PlanLimitsCard';
import PeriodSelector from './PeriodSelector';
import OverviewStats from './OverviewStats';
import DailyChart from './DailyChart';
import TopCampaigns from './TopCampaigns';
import EntryTypeTable from './EntryTypeTable';

interface IShortcut {
  to: string;
  icon: IconDefinition;
  label: string;
}

type StatsState = 'loading' | 'ready' | 'failed';

const DEFAULT_PERIOD: DashboardPeriod = 30;

/** `?days=` of the URL, validated against 7/30/90 (default 30). */
const readPeriod = (value: string | null): DashboardPeriod => {
  const parsed = Number(value);
  return (DASHBOARD_PERIODS as readonly number[]).includes(parsed) ? (parsed as DashboardPeriod) : DEFAULT_PERIOD;
};

const StatsSkeleton = ({ label }: { label: string }) => (
  <SkeletonGroup label={label} className="flex flex-col gap-6">
    <div className="grid grid-cols-2 gap-3 lg:grid-cols-3 xl:grid-cols-6">
      {Array.from({ length: 6 }, (_, index) => <Skeleton key={index} className="h-24 rounded-lg" />)}
    </div>
    <div className="grid gap-6 lg:grid-cols-12">
      <Skeleton className="h-72 rounded-lg lg:col-span-7" />
      <Skeleton className="h-72 rounded-lg lg:col-span-5" />
    </div>
    <Skeleton className="h-48 rounded-lg" />
  </SkeletonGroup>
);

/**
 * Organizer dashboard (`/admin`, feature 018 US3 + US4, docs/design/dashboard.md): welcome, billing
 * alert, plan and limits (account billing context) and the overview of every readable campaign
 * (`GET api/Dashboard/overview`). The overview has its own state: its loading or error never hides
 * the plan blocks.
 */
const DashboardPage = () => {
  const { t } = useTranslation();
  const [searchParams, setSearchParams] = useSearchParams();
  const days = readPeriod(searchParams.get('days'));

  const [overview, setOverview] = useState<DashboardOverview | null>(null);
  const [statsState, setStatsState] = useState<StatsState>('loading');
  const [reloadKey, setReloadKey] = useState(0);
  const [announce, setAnnounce] = useState('');

  useEffect(() => {
    let cancelled = false;
    setStatsState('loading');
    dashboardService.getOverview(days)
      .then((data) => {
        if (cancelled) return;
        setOverview(data);
        setStatsState('ready');
      })
      .catch(() => {
        if (!cancelled) setStatsState('failed');
      });
    return () => { cancelled = true; };
  }, [days, reloadKey]);

  const changePeriod = useCallback((next: DashboardPeriod) => {
    if (next === days) return;
    setSearchParams((previous) => {
      const params = new URLSearchParams(previous);
      if (next === DEFAULT_PERIOD) params.delete('days');
      else params.set('days', String(next));
      return params;
    }, { replace: true });
    setAnnounce(t('dashboard.stats.showing', { count: next }));
  }, [days, setSearchParams, t]);

  const retryStats = useCallback(() => setReloadKey((key) => key + 1), []);

  // Plan and limits of the account (the provider already loads the subscription with the session).
  const { subscription, subscriptionState, plans, loadPlans, loadSubscription } = useBilling();
  useEffect(() => { void loadPlans(); }, [loadPlans]);
  const retryPlan = useCallback(() => { void loadSubscription(); }, [loadSubscription]);
  const planFailed = subscriptionState === 'failed';
  const planLoading = !subscription && !planFailed;

  const shortcuts: IShortcut[] = useMemo(() => [
    { to: '/campaigns', icon: faBullhorn, label: t('layout.nav.campaigns') },
    { to: '/campaigns/new', icon: faPlus, label: t('layout.nav.newCampaign') },
  ], [t]);

  // First load (or a failure without data): skeleton / error; a period change keeps the previous data.
  const firstLoad = statsState === 'loading' && !overview;
  const refreshing = statsState === 'loading' && !!overview;
  const showError = statsState === 'failed';

  let statsContent: ReactNode;
  if (showError) {
    statsContent = (
      <Alert
        variant="danger"
        action={(
          <Button variant="outline" size="sm" leftIcon={<FontAwesomeIcon icon={faRotateRight} />} onClick={retryStats}>
            {t('dashboard.retry')}
          </Button>
        )}
      >
        {t('dashboard.error.stats')}
      </Alert>
    );
  } else if (firstLoad || !overview) {
    statsContent = <StatsSkeleton label={t('dashboard.welcome.loading')} />;
  } else {
    statsContent = (
      <div
        aria-busy={refreshing || undefined}
        className={cn('flex flex-col gap-6 transition-opacity motion-reduce:transition-none', refreshing && 'opacity-60')}
        data-testid="dashboard-stats"
      >
        <OverviewStats overview={overview} />
        <div className="grid gap-6 lg:grid-cols-12">
          <div className="lg:col-span-7"><DailyChart overview={overview} /></div>
          <div className="lg:col-span-5"><TopCampaigns overview={overview} /></div>
        </div>
        <EntryTypeTable overview={overview} />
      </div>
    );
  }

  return (
    <PageContainer className="flex flex-col gap-8">
      <WelcomeHeader
        overview={overview}
        status={statsState === 'failed' ? 'error' : overview ? 'ready' : 'loading'}
      />

      <BillingAlert subscription={subscription} />

      {planFailed ? (
        <Alert
          variant="warning"
          action={(
            <Button variant="outline" size="sm" leftIcon={<FontAwesomeIcon icon={faRotateRight} />} onClick={retryPlan}>
              {t('dashboard.retry')}
            </Button>
          )}
        >
          {t('dashboard.error.plan')}
        </Alert>
      ) : (
        <div className="grid gap-6 lg:grid-cols-12">
          <PlanSummaryCard subscription={subscription} plans={plans} loading={planLoading} />
          <PlanLimitsCard subscription={subscription} plans={plans} loading={planLoading} />
        </div>
      )}

      <section aria-labelledby="dashboard-stats-title" className="flex flex-col gap-4">
        <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
          <div>
            <h2 id="dashboard-stats-title" className="font-display text-xl font-semibold">{t('dashboard.stats.title')}</h2>
            <p className="text-sm text-muted-foreground">{t('dashboard.stats.subtitle')}</p>
          </div>
          <div className="flex items-center gap-3">
            {refreshing && <Spinner size="sm" label={t('dashboard.welcome.loading')} />}
            <PeriodSelector value={days} onChange={changePeriod} />
          </div>
        </div>
        <p aria-live="polite" className="sr-only">{announce}</p>
        {statsContent}
      </section>

      <Card className="overflow-hidden lg:max-w-md">
        <nav aria-label={t('adminUi.dashboard.shortcuts')}>
          <ul className="divide-y divide-border">
            {shortcuts.map((item) => (
              <li key={item.to}>
                <Link
                  to={item.to}
                  className={cn(
                    'flex min-h-14 items-center gap-3 px-5 py-3 text-sm font-semibold text-foreground transition-colors duration-150 hover:bg-surface-2',
                    focusRing,
                    'focus-visible:-outline-offset-2',
                  )}
                >
                  <FontAwesomeIcon icon={item.icon} fixedWidth aria-hidden="true" className="text-muted-foreground" />
                  <span className="flex-1">{item.label}</span>
                  <FontAwesomeIcon icon={faChevronRight} aria-hidden="true" className="text-xs text-muted-foreground" />
                </Link>
              </li>
            ))}
          </ul>
        </nav>
      </Card>
    </PageContainer>
  );
};

export default DashboardPage;
