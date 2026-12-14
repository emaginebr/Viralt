import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faBullhorn, faEye, faShareNodes, faTicket, faUserPlus, faUsers, type IconDefinition,
} from '@fortawesome/free-solid-svg-icons';
import { Card, cn } from '../../Components/ui';
import type { DashboardOverview } from '../../types/dashboard';
import { COMPACT_ABOVE, formatFull, formatTile } from './dashboardFormat';

interface StatTileDef {
  id: string;
  label: string;
  value: number;
  icon: IconDefinition;
  iconClass: string;
  extra?: string;
}

export interface OverviewStatsProps {
  overview: DashboardOverview;
}

/**
 * Six tiles of the overview (docs/design/dashboard.md §6.2): active campaigns, participants, new in
 * the period, points, referrals and views. Each tile is a `<div>` group with `dt`/`dd` (valid `<dl>`).
 */
export const OverviewStats = ({ overview }: OverviewStatsProps) => {
  const { t, i18n } = useTranslation();
  const locale = i18n.language;
  const { totals } = overview;

  const tiles: StatTileDef[] = [
    { id: 'activeCampaigns', label: t('dashboard.stats.activeCampaigns'), value: totals.activeCampaigns, icon: faBullhorn, iconClass: 'bg-primary-subtle text-primary' },
    { id: 'participants', label: t('dashboard.stats.participants'), value: totals.participants, icon: faUsers, iconClass: 'bg-success-subtle text-success' },
    {
      id: 'newInPeriod', label: t('dashboard.stats.newInPeriod'), value: overview.periodParticipants, icon: faUserPlus,
      iconClass: 'bg-info-subtle text-info', extra: t('dashboard.stats.lastDays', { days: overview.days }),
    },
    { id: 'points', label: t('dashboard.stats.points'), value: totals.points, icon: faTicket, iconClass: 'bg-warning-subtle text-warning' },
    { id: 'referrals', label: t('dashboard.stats.referrals'), value: totals.referrals, icon: faShareNodes, iconClass: 'bg-primary-subtle text-primary' },
    { id: 'views', label: t('dashboard.stats.views'), value: totals.views, icon: faEye, iconClass: 'bg-info-subtle text-info' },
  ];

  return (
    <dl className="grid grid-cols-2 gap-3 lg:grid-cols-3 xl:grid-cols-6" data-testid="dashboard-tiles">
      {tiles.map((tile) => {
        const full = formatFull(tile.value, locale);
        const compact = tile.value > COMPACT_ABOVE;
        return (
          <Card key={tile.id} className="flex flex-col gap-1 p-4" data-testid={`stat-${tile.id}`}>
            <dt className="flex items-center gap-2 text-sm text-muted-foreground">
              <span aria-hidden="true" className={cn('inline-flex size-9 shrink-0 items-center justify-center rounded-md', tile.iconClass)}>
                <FontAwesomeIcon icon={tile.icon} fixedWidth />
              </span>
              {tile.label}
            </dt>
            <dd
              className="order-first font-display text-3xl font-bold tabular-nums text-foreground"
              title={compact ? full : undefined}
              aria-label={compact ? full : undefined}
            >
              {formatTile(tile.value, locale)}
            </dd>
            {tile.extra && <dd className="text-xs text-muted-foreground">{tile.extra}</dd>}
          </Card>
        );
      })}
    </dl>
  );
};

export default OverviewStats;
