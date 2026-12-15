import { useState, useEffect, useRef } from 'react';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faCalendar, faChartColumn, faCheck, faCode, faCopy, faEye, faFlagCheckered, faPen, faTrophy, faUsers,
  type IconDefinition,
} from '@fortawesome/free-solid-svg-icons';
import { useParams, Link, useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { useCampaign } from '../../hooks/useCampaign';
import { usePrize } from '../../hooks/usePrize';
import { useCampaignEntry } from '../../hooks/useCampaignEntry';
import { useContainerWidth } from '../../hooks/useContainerWidth';
import type { CampaignInfo } from '../../types/campaign';
import type { CampaignAnalytics } from '../../types/analytics';
import type { EntryMethod } from '../../types/campaignEntry';
import type { PrizeInfo } from '../../types/prize';
import { analyticsService } from '../../Services/analyticsService';
import { campaignToFormState } from '../../Services/campaignFormMapping';
import { buildPreviewModel } from '../../Services/campaignPreviewModel';
import CampaignPreview from '../../Components/CampaignPreview';
import { selectedCampaignBrand, useBuilderBrands } from '../CampaignBuilderPage/useBuilderBrands';
import PerformanceSection from './PerformanceSection';
import { PageContainer, PageHeader } from '../../Components/ui/PageContainer';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '../../Components/ui/Card';
import { Button } from '../../Components/ui/Button';
import { Badge } from '../../Components/ui/Badge';
import { Alert } from '../../Components/ui/Alert';
import { cn, focusRing } from '../../Components/ui/cn';
import { Skeleton, SkeletonGroup, SkeletonText, SkeletonTitle } from '../../Components/ui/Skeleton';
import Breadcrumb from '../../Components/Breadcrumb';
import { CampaignStatusBadge, entryTypeKey } from '../../Components/CampaignStatusBadge';
import ReadOnlyNotice from '../../Components/ReadOnlyNotice';
import TeamOwnerBadge from '../../Components/TeamOwnerBadge';
import { accessOf } from '../../types/access';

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

  const { getCampaignById, getCampaignFull, endCampaign } = useCampaign();
  const { listByCampaign: listPrizes, getPrizeById } = usePrize();
  const { listEntryMethods } = useCampaignEntry();
  // Same band rule as the builder (docs/design/campaign-detail.md §2.1): the width of the page
  // container decides, never the viewport.
  const { ref: detailRef, band } = useContainerWidth();
  const isNarrow = band === 'narrow';
  // Brand (fresh from the list, else the one the campaign came with) and the network catalog.
  const brandsState = useBuilderBrands({ enabled: true });

  const [campaign, setCampaign] = useState<CampaignInfo | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [embedCopied, setEmbedCopied] = useState(false);
  const [analytics, setAnalytics] = useState<CampaignAnalytics | null>(null);
  const [analyticsLoading, setAnalyticsLoading] = useState(true);
  const [analyticsError, setAnalyticsError] = useState(false);
  /** Tasks and prizes of the preview (loaded after the campaign; a failure only hides the preview). */
  const [previewData, setPreviewData] = useState<{ entries: EntryMethod[]; prizes: PrizeInfo[] } | null>(null);
  const [previewFailed, setPreviewFailed] = useState(false);
  /** Feature 020: inline confirmation to end the campaign (no modal). */
  const [endConfirmOpen, setEndConfirmOpen] = useState(false);
  const [ending, setEnding] = useState(false);
  const [endError, setEndError] = useState<string | null>(null);
  const endTriggerRef = useRef<HTMLButtonElement>(null);
  const endTitleRef = useRef<HTMLHeadingElement>(null);
  /** Where focus goes after the confirmation closes: back to the trigger (cancel) or nowhere (ended). */
  const restoreEndFocus = useRef(false);

  useEffect(() => {
    if (endConfirmOpen) {
      endTitleRef.current?.focus();
    } else if (restoreEndFocus.current) {
      restoreEndFocus.current = false;
      endTriggerRef.current?.focus();
    }
  }, [endConfirmOpen]);

  // The campaign is read like the builder reads it to edit (feature 015, T017): full owner read
  // (REST), tasks from the organizer list (GraphQL as fallback) and every prize in full.
  useEffect(() => {
    if (campaignIdNum <= 0) return undefined;
    let cancelled = false;

    const loadEntries = async (canWrite: boolean): Promise<EntryMethod[]> => {
      // Feature 016: the REST list (secret code, stats) needs write access; readers go to GraphQL.
      if (canWrite) {
        try {
          const listed = await listEntryMethods(campaignIdNum);
          if (listed.sucesso) return listed.entryMethods;
        } catch {
          // falls back to GraphQL below
        }
      }
      const detail = await getCampaignById(campaignIdNum);
      return detail.entryMethods ?? [];
    };

    const loadPrizes = async (): Promise<PrizeInfo[]> => {
      const listed = await listPrizes(campaignIdNum);
      if (!listed.sucesso) throw new Error(listed.mensagem || 'Failed to load prizes');
      return Promise.all(listed.prizes.map(async (prize) => {
        const full = await getPrizeById(prize.prizeId);
        if (!full.sucesso || !full.prize) throw new Error(full.mensagem || 'Failed to load prize');
        return full.prize;
      }));
    };

    setLoading(true);
    setError(null);
    setPreviewData(null);
    setPreviewFailed(false);
    getCampaignFull(campaignIdNum)
      .then((result) => {
        if (cancelled) return;
        if (!result.sucesso || !result.campaign) {
          setError(result.mensagem || t('campaignDetail.notFound'));
          return;
        }
        setCampaign(result.campaign);
        Promise.all([loadEntries(accessOf(result.campaign).canWrite), loadPrizes()])
          .then(([entries, prizes]) => { if (!cancelled) setPreviewData({ entries, prizes }); })
          .catch(() => { if (!cancelled) setPreviewFailed(true); });
      })
      .catch((err) => { if (!cancelled) setError(err instanceof Error ? err.message : t('campaignDetail.loadFailed')); })
      .finally(() => { if (!cancelled) setLoading(false); });
    return () => { cancelled = true; };
  }, [campaignIdNum, getCampaignById, getCampaignFull, listEntryMethods, listPrizes, getPrizeById, t]);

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

  const openEndConfirm = () => {
    setEndError(null);
    setEndConfirmOpen(true);
  };

  const cancelEndConfirm = () => {
    setEndError(null);
    restoreEndFocus.current = true;
    setEndConfirmOpen(false);
  };

  const confirmEndCampaign = async () => {
    setEnding(true);
    setEndError(null);
    try {
      const result = await endCampaign(campaignIdNum);
      if (!result.sucesso) {
        setEndError(result.mensagem || t('campaignDetail.end.failed'));
        return;
      }
      const ended = result.campaign;
      setCampaign((prev) => (prev ? { ...prev, status: ended?.status ?? 3 } : prev));
      setEndConfirmOpen(false);
      toast.success(t('campaignDetail.end.success'));
    } catch (err) {
      setEndError(err instanceof Error && err.message ? err.message : t('campaignDetail.end.failed'));
    } finally {
      setEnding(false);
    }
  };

  const breadcrumbLabel = t('shared.breadcrumb');

  if (loading) {
    return (
      <PageContainer variant="builder">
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

  // Preview: same model and component as the builder, built from the saved campaign (inert, no
  // request; research R5). The brand comes fresh from the account list when it is there.
  const brandId = campaign.brandId ?? campaign.brand?.brandId ?? null;
  const campaignBrand = selectedCampaignBrand(brandId, brandsState.findBrand(brandId), campaign.brand);
  const previewModel = previewData
    ? buildPreviewModel(
      campaignToFormState(campaign, previewData.entries, previewData.prizes),
      campaign,
      { brand: campaignBrand, networks: brandsState.networks },
    )
    : null;
  const previewNote = t('campaignDetail.preview.note');
  // Feature 016 (teams.md §6.3): read access hides the write actions (missing access = owner).
  const access = accessOf(campaign);
  // Feature 020: writers end a campaign that is not Ended (3) nor Archived (5).
  const canEnd = access.canWrite && campaign.status !== 3 && campaign.status !== 5;

  return (
    <PageContainer variant="builder">
      {/*
        Bands by the width of this container (campaign-detail.md §2.1):
        narrow < 896 px: one column, "Ver preview" in the header;
        medium 896–1279: content | preview 301 px (zoom 0.75);
        wide ≥ 1280 px: content | preview 399 px (zoom 1). Same DOM order everywhere.
      */}
      <div ref={detailRef} className="@container/detail" data-band={band}>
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
          actions={(
            <>
              {isNarrow && previewModel && <CampaignPreview model={previewModel} variant="button" note={previewNote} />}
              {access.canWrite && (
                <Button
                  leftIcon={<FontAwesomeIcon icon={faPen} aria-hidden="true" />}
                  onClick={() => navigate(`/campaigns/${campaignIdNum}/edit`)}
                >
                  {t('campaignDetail.edit')}
                </Button>
              )}
              {canEnd && !endConfirmOpen && (
                <Button
                  ref={endTriggerRef}
                  variant="secondary"
                  leftIcon={<FontAwesomeIcon icon={faFlagCheckered} aria-hidden="true" />}
                  onClick={openEndConfirm}
                >
                  {t('campaignDetail.end.button')}
                </Button>
              )}
            </>
          )}
        />

        {canEnd && endConfirmOpen && (
          <section
            id="end-campaign-confirm"
            data-testid="end-campaign-confirm"
            aria-labelledby="end-campaign-title"
            className="mb-6 rounded-lg border border-l-4 border-warning/30 border-l-warning bg-warning-subtle p-5"
          >
            <h2
              id="end-campaign-title"
              ref={endTitleRef}
              tabIndex={-1}
              className="flex items-center gap-2 font-display text-lg font-bold focus:outline-none"
            >
              <FontAwesomeIcon icon={faFlagCheckered} aria-hidden="true" className="text-warning" />
              {t('campaignDetail.end.title')}
            </h2>
            <p className="mt-2 text-sm text-foreground">{t('campaignDetail.end.description')}</p>
            {endError && <Alert variant="danger" className="mt-4">{endError}</Alert>}
            <div className="mt-4 flex flex-wrap gap-2">
              <Button
                variant="danger"
                loading={ending}
                loadingText={t('campaignDetail.end.confirming')}
                onClick={() => { void confirmEndCampaign(); }}
              >
                {t('campaignDetail.end.confirm')}
              </Button>
              <Button variant="outline" disabled={ending} onClick={cancelEndConfirm}>
                {t('campaignDetail.end.cancel')}
              </Button>
            </div>
          </section>
        )}

        {!access.canWrite && <ReadOnlyNotice ownerName={campaign.owner?.name} className="mb-6" />}

        <div className="mb-6 flex flex-wrap items-center gap-2">
          <TeamOwnerBadge item={campaign} />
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

        <div className="grid items-start gap-6 @builder-medium/detail:grid-cols-[minmax(0,1fr)_301px] @builder-wide/detail:grid-cols-[minmax(0,1fr)_399px]">
          {/* Main column: its grids follow its own width (`@container/main`), not the viewport. */}
          <div className="@container/main flex min-w-0 flex-col gap-6">
            <section aria-labelledby="campaign-stats" aria-busy={analyticsLoading || undefined}>
              <h2 id="campaign-stats" className="sr-only">{t('campaignDetail.statsTitle')}</h2>
              {analyticsLoading ? (
                <SkeletonGroup label={t('campaignDetail.statsLoading')} className="grid gap-4 @2xl/main:grid-cols-3">
                  <Skeleton className="h-[5.5rem] rounded-lg" />
                  <Skeleton className="h-[5.5rem] rounded-lg" />
                  <Skeleton className="h-[5.5rem] rounded-lg" />
                </SkeletonGroup>
              ) : analyticsError || !analytics ? (
                <Alert variant="danger">{t('campaignDetail.statsFailed')}</Alert>
              ) : (
                <dl className="grid gap-4 @2xl/main:grid-cols-3 [&>*]:min-w-0">
                  <StatCard icon={faUsers} value={analytics.totalParticipants} label={t('campaignDetail.participants')} locale={i18n.language} />
                  <StatCard icon={faChartColumn} value={analytics.totalEntries} label={t('campaignDetail.totalEntries')} locale={i18n.language} />
                  <StatCard icon={faEye} value={analytics.totalViews} label={t('campaignDetail.views')} locale={i18n.language} />
                </dl>
              )}
            </section>

            <PerformanceSection campaignId={campaignIdNum} startTime={campaign.startTime} />

            <section aria-labelledby="campaign-actions">
              <h2 id="campaign-actions" className="mb-4 font-display text-xl font-bold">{t('campaignDetail.manageTitle')}</h2>
              <div className="grid gap-4 @2xl/main:grid-cols-3 [&>*]:min-w-0">
                <ActionCard
                  icon={faUsers}
                  title={t('campaignDetail.manageParticipants')}
                  description={t('campaignDetail.manageParticipantsHint')}
                  to={`/campaigns/${campaignIdNum}/participants`}
                  linkLabel={t('campaignDetail.viewParticipants')}
                />
                {/* Readers see the winners (R) but do not draw them (P). */}
                <ActionCard
                  icon={faTrophy}
                  title={access.canViewPersonalData ? t('campaignDetail.selectWinners') : t('campaignDetail.viewWinners')}
                  description={access.canViewPersonalData ? t('campaignDetail.selectWinnersHint') : t('campaignDetail.viewWinnersHint')}
                  to={`/campaigns/${campaignIdNum}/winners`}
                  linkLabel={access.canViewPersonalData ? t('campaignDetail.selectWinners') : t('campaignDetail.viewWinners')}
                />
                {access.canWrite && (
                  <ActionCard
                    icon={faPen}
                    title={t('campaignDetail.editCampaign')}
                    description={t('campaignDetail.editCampaignHint')}
                    to={`/campaigns/${campaignIdNum}/edit`}
                    linkLabel={t('campaignDetail.editCampaign')}
                  />
                )}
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
          </div>

          {/* The panel is already sticky (`top-24`); not reapplied here. */}
          {!isNarrow && (previewModel ? (
            <CampaignPreview model={previewModel} variant="panel" band={band} note={previewNote} className="self-stretch" />
          ) : !previewFailed && (
            // Preview data still loading: decorative frame placeholder.
            <Skeleton className={cn('self-start rounded-[2.5rem]', band === 'wide' ? 'h-[44rem]' : 'h-[33rem]')} />
          ))}
        </div>
      </div>
    </PageContainer>
  );
};

export default CampaignDetailPage;
