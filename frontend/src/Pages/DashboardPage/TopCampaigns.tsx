import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faPlus, faTrophy } from '@fortawesome/free-solid-svg-icons';
import { Button, Card, cn, focusRing } from '../../Components/ui';
import { CampaignStatusBadge } from '../../Components/CampaignStatusBadge';
import type { DashboardOverview } from '../../types/dashboard';
import { formatFull } from './dashboardFormat';

export interface TopCampaignsProps {
  overview: DashboardOverview;
}

/**
 * "Campanhas em destaque" (docs/design/dashboard.md §6.4): the campaigns with the most new
 * participants in the period, each one linking to `/campaigns/{id}`.
 */
export const TopCampaigns = ({ overview }: TopCampaignsProps) => {
  const { t, i18n } = useTranslation();
  const locale = i18n.language;
  const titleId = 'dashboard-top-title';
  const campaigns = overview.topCampaigns;

  return (
    <Card as="section" aria-labelledby={titleId} className="h-full p-5" data-testid="dashboard-top">
      <h3 id={titleId} className="font-display text-lg font-semibold">{t('dashboard.top.title')}</h3>
      <p className="mb-4 text-sm text-muted-foreground">{t('dashboard.top.desc', { days: overview.days })}</p>
      {campaigns.length === 0 ? (
        <div className="flex flex-col items-center gap-3 py-6 text-center" data-testid="dashboard-top-empty">
          <FontAwesomeIcon icon={faTrophy} aria-hidden="true" className="text-2xl text-muted-foreground" />
          <p className="text-muted-foreground">{t('dashboard.top.empty')}</p>
          {overview.totals.campaigns === 0 && (
            <Button asChild size="sm" leftIcon={<FontAwesomeIcon icon={faPlus} aria-hidden="true" />}>
              <Link to="/campaigns/new">{t('dashboard.welcome.createFirst')}</Link>
            </Button>
          )}
        </div>
      ) : (
        <ol className="divide-y divide-border">
          {campaigns.map((campaign, index) => (
            <li key={campaign.campaignId}>
              <Link
                to={`/campaigns/${campaign.campaignId}`}
                className={cn(
                  'flex min-h-14 items-center gap-3 rounded-sm py-3 transition-colors duration-150 hover:bg-surface-2',
                  focusRing,
                )}
              >
                <span aria-hidden="true" className="inline-flex size-8 shrink-0 items-center justify-center rounded-full bg-surface-2 font-display text-sm font-bold tabular-nums">
                  {index + 1}
                </span>
                <span className="min-w-0 flex-1">
                  <span className="block truncate font-semibold text-foreground">{campaign.title}</span>
                  <span className="block text-sm tabular-nums text-muted-foreground">
                    {t('dashboard.top.row', {
                      period: formatFull(campaign.periodParticipants, locale),
                      total: formatFull(campaign.totalParticipants, locale),
                    })}
                  </span>
                </span>
                <CampaignStatusBadge status={campaign.status} className="shrink-0" />
              </Link>
            </li>
          ))}
        </ol>
      )}
    </Card>
  );
};

export default TopCampaigns;
