import { useState, useEffect } from 'react';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faCalendar, faChartColumn, faCheck, faCode, faCopy, faEye, faPen, faTrophy, faUsers,
  type IconDefinition,
} from '@fortawesome/free-solid-svg-icons';
import { useParams, Link, useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { useCampaign } from '../../hooks/useCampaign';
import type { CampaignInfo } from '../../types/campaign';
import type { CampaignAnalytics } from '../../types/analytics';
import { analyticsService } from '../../Services/analyticsService';
import { PageContainer, PageHeader } from '../../Components/ui/PageContainer';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '../../Components/ui/Card';
import { Button } from '../../Components/ui/Button';
import { Badge } from '../../Components/ui/Badge';
import { Alert } from '../../Components/ui/Alert';
import { cn, focusRing } from '../../Components/ui/cn';
import { Skeleton, SkeletonGroup, SkeletonText, SkeletonTitle } from '../../Components/ui/Skeleton';
import Breadcrumb from '../../Components/Breadcrumb';
import { CampaignStatusBadge, entryTypeKey } from '../../Components/CampaignStatusBadge';

interface StatCardProps {
  icon: IconDefinition;
  value: number;
  label: string;
  locale: string;
}

/**
 * One group of the stats <dl>: the card is the <div> that directly holds only its <dt>/<dd> pair
 * (valid <dl>); the decorative icon lives inside the <dd>, positioned against the card.
 */
const StatCard = ({ icon, value, label, locale }: StatCardProps) => (
  <Card className="relative flex min-h-[5.5rem] flex-col justify-center p-5 pl-[5.25rem]">
    <dt className="text-sm text-muted-foreground">{label}</dt>
    <dd className="order-first font-display text-3xl font-bold tabular-nums">
      <span aria-hidden="true" className="absolute left-5 top-1/2 inline-flex size-12 -translate-y-1/2 items-center justify-center rounded-full bg-primary-subtle text-xl text-primary">
        <FontAwesomeIcon icon={icon} />
      </span>
      {(value ?? 0).toLocaleString(locale)}
    </dd>
  </Card>
);

interface ActionCardProps {
  icon: IconDefinition;
  title: string;
  description: string;
  to: string;
  linkLabel: string;
}

const ActionCard = ({ icon, title, description, to, linkLabel }: ActionCardProps) => (
  <Card variant="interactive" className="flex flex-col">
    <CardHeader>
      <div className="flex items-start gap-3">
        <span aria-hidden="true" className="inline-flex size-11 shrink-0 items-center justify-center rounded-md bg-muted text-lg text-accent">
          <FontAwesomeIcon icon={icon} />
        </span>
        <div>
          <CardTitle as="h3">{title}</CardTitle>
          <CardDescription>{description}</CardDescription>
        </div>
      </div>
    </CardHeader>
    <CardContent className="mt-auto">
      <Button asChild variant="outline" size="sm">
        <Link to={to}>{linkLabel}</Link>
      </Button>
    </CardContent>
  </Card>
);

const CampaignDetailPage = () => {
  const { t, i18n } = useTranslation();
  const navigate = useNavigate();
  const { campaignId } = useParams<{ campaignId: string }>();
  const campaignIdNum = parseInt(campaignId || '0', 10);

  const { getCampaignById } = useCampaign();

  const [campaign, setCampaign] = useState<CampaignInfo | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [embedCopied, setEmbedCopied] = useState(false);
  const [analytics, setAnalytics] = useState<CampaignAnalytics | null>(null);
  const [analyticsLoading, setAnalyticsLoading] = useState(true);
  const [analyticsError, setAnalyticsError] = useState(false);

  useEffect(() => {
    if (campaignIdNum > 0) {
      setLoading(true);
      getCampaignById(campaignIdNum)
        .then((result) => {
          if (result.sucesso && result.campaign) {
            setCampaign(result.campaign);
          } else {
            setError(result.mensagem || t('campaignDetail.notFound'));
          }
        })
        .catch((err) => setError(err instanceof Error ? err.message : t('campaignDetail.loadFailed')))
        .finally(() => setLoading(false));
    }
  }, [campaignIdNum, getCampaignById, t]);

  // Numbers come from the admin `campaignAnalytics` query (counted from the participants): the
  // Campaign.TotalEntries/TotalParticipants columns are not kept up to date by the public flows.
  useEffect(() => {
    if (campaignIdNum <= 0) return undefined;
    let cancelled = false;
    setAnalyticsLoading(true);
    setAnalyticsError(false);
    analyticsService.getCampaignAnalytics(campaignIdNum)
      .then((data) => { if (!cancelled) setAnalytics(data ?? null); })
      .catch(() => { if (!cancelled) setAnalyticsError(true); })
      .finally(() => { if (!cancelled) setAnalyticsLoading(false); });
    return () => { cancelled = true; };
  }, [campaignIdNum]);

  const getEmbedCode = () => {
    if (!campaign?.slug) return '';
    const baseUrl = window.location.origin;
    return `<iframe src="${baseUrl}/c/${campaign.slug}" width="100%" height="600" frameborder="0"></iframe>`;
  };

  const copyEmbedCode = () => {
    navigator.clipboard.writeText(getEmbedCode()).then(() => {
      setEmbedCopied(true);
      toast.success(t('embedCode.copiedToast'));
      setTimeout(() => setEmbedCopied(false), 2000);
    });
  };

  const breadcrumbLabel = t('shared.breadcrumb');

  if (loading) {
    return (
      <PageContainer>
        <SkeletonGroup label={t('campaignDetail.loading')} className="@container/page flex flex-col gap-6">
          <Skeleton className="h-4 w-40" />
          <SkeletonTitle />
          <SkeletonText lines={2} />
          <div className="grid gap-4 @2xl/page:grid-cols-3">
            <Skeleton className="h-24 rounded-lg" />
            <Skeleton className="h-24 rounded-lg" />
            <Skeleton className="h-24 rounded-lg" />
          </div>
        </SkeletonGroup>
      </PageContainer>
    );
  }

  if (error || !campaign) {
    return (
      <PageContainer>
        <PageHeader
          breadcrumb={<Breadcrumb className="mb-1" label={breadcrumbLabel} items={[{ label: t('layout.nav.campaigns'), to: '/campaigns' }, { label: t('campaignDetail.notFoundTitle') }]} />}
          title={t('campaignDetail.notFoundTitle')}
        />
        <Alert variant="danger" className="mb-6">{error || t('campaignDetail.notFound')}</Alert>
        <Link to="/campaigns">{t('campaignDetail.backToCampaigns')}</Link>
      </PageContainer>
    );
  }

  const formatDate = (value: string | null) => (value ? new Date(value).toLocaleDateString(i18n.language) : null);

  return (
    <PageContainer>
      <PageHeader
        breadcrumb={
          <Breadcrumb
            className="mb-1"
            label={breadcrumbLabel}
            items={[
              { label: t('layout.nav.campaigns'), to: '/campaigns' },
              { label: campaign.title },
            ]}
          />
        }
        title={campaign.title}
        description={campaign.description}
        actions={
          <Button
            leftIcon={<FontAwesomeIcon icon={faPen} aria-hidden="true" />}
            onClick={() => navigate(`/campaigns/${campaignIdNum}/edit`)}
          >
            {t('campaignDetail.edit')}
          </Button>
        }
      />

      <div className="mb-8 flex flex-wrap items-center gap-2">
        <CampaignStatusBadge status={campaign.status} />
        {campaign.slug && <Badge variant="info" className="font-mono">/{campaign.slug}</Badge>}
        <Badge variant="neutral">{t(entryTypeKey(campaign.entryType))}</Badge>
        <span className="inline-flex items-center gap-1.5 text-sm text-muted-foreground">
          <FontAwesomeIcon icon={faCalendar} aria-hidden="true" />
          <span className="sr-only">{t('campaignDetail.period')}:</span>
          <span className="tabular-nums">
            {formatDate(campaign.startTime) ?? t('campaignDetail.noStartDate')}
            {' – '}
            {formatDate(campaign.endTime) ?? t('campaignDetail.noEndDate')}
          </span>
        </span>
      </div>

      {/* Columns follow the content width (sidebar open), not the viewport (builder-layout.md §6). */}
      <section aria-labelledby="campaign-stats" aria-busy={analyticsLoading || undefined} className="@container/page mb-8">
        <h2 id="campaign-stats" className="sr-only">{t('campaignDetail.statsTitle')}</h2>
        {analyticsLoading ? (
          <SkeletonGroup label={t('campaignDetail.statsLoading')} className="grid gap-4 @2xl/page:grid-cols-3">
            <Skeleton className="h-[5.5rem] rounded-lg" />
            <Skeleton className="h-[5.5rem] rounded-lg" />
            <Skeleton className="h-[5.5rem] rounded-lg" />
          </SkeletonGroup>
        ) : analyticsError || !analytics ? (
          <Alert variant="danger">{t('campaignDetail.statsFailed')}</Alert>
        ) : (
          <dl className="grid gap-4 @2xl/page:grid-cols-3 [&>*]:min-w-0">
            <StatCard icon={faUsers} value={analytics.totalParticipants} label={t('campaignDetail.participants')} locale={i18n.language} />
            <StatCard icon={faChartColumn} value={analytics.totalEntries} label={t('campaignDetail.totalEntries')} locale={i18n.language} />
            <StatCard icon={faEye} value={analytics.totalViews} label={t('campaignDetail.views')} locale={i18n.language} />
          </dl>
        )}
      </section>

      <section aria-labelledby="campaign-actions" className="@container/page mb-8">
        <h2 id="campaign-actions" className="mb-4 font-display text-xl font-bold">{t('campaignDetail.manageTitle')}</h2>
        <div className="grid gap-4 @2xl/page:grid-cols-3 [&>*]:min-w-0">
          <ActionCard
            icon={faUsers}
            title={t('campaignDetail.manageParticipants')}
            description={t('campaignDetail.manageParticipantsHint')}
            to={`/campaigns/${campaignIdNum}/participants`}
            linkLabel={t('campaignDetail.viewParticipants')}
          />
          <ActionCard
            icon={faTrophy}
            title={t('campaignDetail.selectWinners')}
            description={t('campaignDetail.selectWinnersHint')}
            to={`/campaigns/${campaignIdNum}/winners`}
            linkLabel={t('campaignDetail.selectWinners')}
          />
          <ActionCard
            icon={faPen}
            title={t('campaignDetail.editCampaign')}
            description={t('campaignDetail.editCampaignHint')}
            to={`/campaigns/${campaignIdNum}/edit`}
            linkLabel={t('campaignDetail.editCampaign')}
          />
        </div>
      </section>

      {campaign.slug && (
        <Card as="section" aria-labelledby="campaign-embed">
          <CardHeader>
            <div>
              <CardTitle id="campaign-embed" className="flex items-center gap-2">
                <FontAwesomeIcon icon={faCode} aria-hidden="true" />
                {t('embedCode.title')}
              </CardTitle>
              <CardDescription>{t('campaignDetail.embedDescription')}</CardDescription>
            </div>
          </CardHeader>
          <CardContent className="flex flex-col gap-3">
            <pre
              role="region"
              tabIndex={0}
              aria-label={t('embedCode.label')}
              className={cn('relative overflow-x-auto rounded-md border border-border bg-background p-4 font-mono text-sm', focusRing)}
            >
              <code>{getEmbedCode()}</code>
            </pre>
            <div>
              <Button
                variant={embedCopied ? 'secondary' : 'outline'}
                leftIcon={<FontAwesomeIcon icon={embedCopied ? faCheck : faCopy} aria-hidden="true" />}
                onClick={copyEmbedCode}
              >
                {embedCopied ? t('embedCode.copied') : t('embedCode.copy')}
              </Button>
            </div>
          </CardContent>
        </Card>
      )}
    </PageContainer>
  );
};

export default CampaignDetailPage;
