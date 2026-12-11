import { useCallback, useEffect, useMemo, useState, type ReactNode } from 'react';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faCalendarDay, faChartColumn, faListCheck, faPlus, faRotateRight, type IconDefinition,
} from '@fortawesome/free-solid-svg-icons';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { analyticsService } from '../../Services/analyticsService';
import { getEntryAction } from '../../Services/entryActionCatalog';
import type { CampaignPerformance, DailyRegistration, EntryPerformance } from '../../types/analytics';
import { Alert } from '../../Components/ui/Alert';
import { Button } from '../../Components/ui/Button';
import { Skeleton, SkeletonGroup } from '../../Components/ui/Skeleton';
import ChartCard from '../../Components/charts/ChartCard';
import ChartDataTable from '../../Components/charts/ChartDataTable';
import DailyBarChart, {
  bestDayIndex, formatCount, formatDayDate, formatDayLong,
} from '../../Components/charts/DailyBarChart';
import RankedBarList, { rankEntries, type RankedEntry } from '../../Components/charts/RankedBarList';

export interface PerformanceSectionProps {
  campaignId: number;
  /** Campaign start (to say "A campanha começa em …" while it has no registrations). */
  startTime: string | null;
}

type PerformanceStatus = 'loading' | 'error' | 'ready';

const DAILY_ID = 'perf-daily';
const ENTRIES_ID = 'perf-entries';

/** Skeleton bar heights of the daily chart (decorative). */
const SKELETON_HEIGHTS = ['h-10', 'h-16', 'h-24', 'h-12', 'h-32', 'h-20', 'h-28', 'h-14', 'h-36', 'h-24', 'h-16', 'h-40', 'h-20', 'h-28'];

interface EmptyStateProps {
  icon: IconDefinition;
  title: string;
  hint?: string;
  action?: ReactNode;
}

const EmptyState = ({ icon, title, hint, action }: EmptyStateProps) => (
  <div className="flex min-h-48 flex-col items-center justify-center gap-2 py-10 text-center">
    <FontAwesomeIcon icon={icon} className="text-2xl text-muted-foreground" aria-hidden="true" />
    <p className="font-semibold text-foreground">{title}</p>
    {hint && <p className="max-w-sm text-sm text-muted-foreground">{hint}</p>}
    {action}
  </div>
);

/** Start date in the future (parsed like the header of the page). */
const isFuture = (value: string | null): boolean => {
  if (!value) return false;
  const time = new Date(value).getTime();
  return Number.isFinite(time) && time > Date.now();
};

/**
 * "Cadastros por dia" and "Tarefas com mais retorno" of the campaign page (feature 015, US1,
 * docs/design/campaign-detail.md §3–§5). One request (`GET api/Campaign/performance/{id}`) feeds
 * both cards; loading or failing here never blocks the rest of the page.
 */
const PerformanceSection = ({ campaignId, startTime }: PerformanceSectionProps) => {
  const { t, i18n } = useTranslation();
  const locale = i18n.language;
  const [status, setStatus] = useState<PerformanceStatus>('loading');
  const [data, setData] = useState<CampaignPerformance | null>(null);
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    if (campaignId <= 0) return undefined;
    let cancelled = false;
    setStatus('loading');
    analyticsService.getCampaignPerformance(campaignId)
      .then((result) => {
        if (cancelled) return;
        setData(result);
        setStatus('ready');
      })
      .catch(() => {
        if (!cancelled) setStatus('error');
      });
    return () => { cancelled = true; };
  }, [campaignId, attempt]);

  const retry = useCallback(() => setAttempt((value) => value + 1), []);

  const daily: DailyRegistration[] = useMemo(() => data?.daily ?? [], [data]);
  const entries: EntryPerformance[] = useMemo(() => rankEntries(data?.entries ?? []), [data]);

  const showTable = t('campaignDetail.performance.showTable');
  const showChart = t('campaignDetail.performance.showChart');
  const dailyTitle = t('campaignDetail.daily.title');
  const entriesTitle = t('campaignDetail.entries.title');

  const errorContent = (announce: boolean) => (
    <Alert
      variant="danger"
      announce={announce}
      action={(
        <Button
          variant="outline"
          size="sm"
          onClick={retry}
          leftIcon={<FontAwesomeIcon icon={faRotateRight} aria-hidden="true" />}
        >
          {t('campaignDetail.performance.retry')}
        </Button>
      )}
    >
      {t('campaignDetail.performance.failed')}
    </Alert>
  );

  // --- Cadastros por dia ---
  const barText = (longDate: string, count: number) =>
    t('campaignDetail.daily.bar', { count, total: formatCount(count, locale), date: longDate });

  const renderDaily = () => {
    if (status === 'loading') {
      return (
        <ChartCard
          id={DAILY_ID}
          title={dailyTitle}
          busy
          description={<Skeleton className="h-4 w-1/2" />}
          showTableLabel={showTable}
          showChartLabel={showChart}
        >
          <SkeletonGroup label={t('campaignDetail.performance.loading')} className="flex h-48 items-end gap-2 pl-10">
            {SKELETON_HEIGHTS.map((height, index) => (
              <Skeleton key={index} className={`${height} min-w-0 flex-1 rounded-b-none`} />
            ))}
          </SkeletonGroup>
        </ChartCard>
      );
    }
    if (status === 'error' || !data) {
      return (
        <ChartCard id={DAILY_ID} title={dailyTitle} showTableLabel={showTable} showChartLabel={showChart}>
          {errorContent(true)}
        </ChartCard>
      );
    }
    if (data.totalParticipants <= 0 || daily.length === 0) {
      const future = isFuture(startTime);
      return (
        <ChartCard id={DAILY_ID} title={dailyTitle} showTableLabel={showTable} showChartLabel={showChart}>
          <EmptyState
            icon={future ? faCalendarDay : faChartColumn}
            title={future
              ? t('campaignDetail.daily.startsOn', { date: new Date(startTime as string).toLocaleDateString(locale) })
              : t('campaignDetail.daily.empty')}
            hint={t('campaignDetail.daily.emptyHint')}
          />
        </ChartCard>
      );
    }

    const total = data.totalParticipants;
    const from = formatDayDate(data.from ?? daily[0].date, locale);
    const to = formatDayDate(data.to ?? daily[daily.length - 1].date, locale);
    const subtitle = t('campaignDetail.daily.subtitle', {
      count: total, total: formatCount(total, locale), from, to, timezone: data.timezone,
    });
    const bestIndex = bestDayIndex(daily);
    const best = bestIndex >= 0 ? daily[bestIndex] : null;
    const bestText = best
      ? t('campaignDetail.daily.bestDay', {
        count: best.registrations, total: formatCount(best.registrations, locale), date: formatDayDate(best.date, locale),
      })
      : null;

    return (
      <ChartCard
        id={DAILY_ID}
        title={dailyTitle}
        description={(
          <>
            <span>{subtitle}</span>
            {bestText && <span>{bestText}</span>}
          </>
        )}
        showTableLabel={showTable}
        showChartLabel={showChart}
        chart={(
          <DailyBarChart
            data={daily}
            locale={locale}
            idPrefix={`${DAILY_ID}-`}
            labels={{ list: dailyTitle, bar: barText, bestSuffix: t('campaignDetail.daily.bestSuffix') }}
          />
        )}
        renderTable={({ id, visible }) => (
          <ChartDataTable
            id={id}
            visible={visible}
            caption={`${dailyTitle}. ${subtitle}`}
            rows={daily}
            rowKey={(day) => day.date}
            columns={[
              {
                key: 'date',
                header: t('campaignDetail.daily.colDate'),
                rowHeader: true,
                cell: (day) => formatDayLong(day.date, locale),
              },
              {
                key: 'registrations',
                header: t('campaignDetail.daily.colRegistrations'),
                numeric: true,
                cell: (day) => formatCount(day.registrations, locale),
              },
            ]}
          />
        )}
      />
    );
  };

  // --- Tarefas com mais retorno ---
  const typeName = (entryType: number): string => {
    const action = getEntryAction(entryType);
    return action ? t(`entryActions.${action.key}.name`) : '';
  };

  const detailText = (entry: RankedEntry) => t('campaignDetail.entries.detail', {
    points: formatCount(entry.points, locale), participants: formatCount(entry.participants, locale),
  });

  const rowText = (rank: number, entry: RankedEntry) => (entry.completions > 0
    ? t('campaignDetail.entries.row', {
      rank,
      title: entry.title,
      completions: formatCount(entry.completions, locale),
      points: formatCount(entry.points, locale),
      participants: formatCount(entry.participants, locale),
    })
    : t('campaignDetail.entries.rowNone', { rank, title: entry.title }));

  const renderEntries = () => {
    const subtitle = t('campaignDetail.entries.subtitle');
    if (status === 'loading') {
      return (
        <ChartCard id={ENTRIES_ID} title={entriesTitle} busy description={subtitle} showTableLabel={showTable} showChartLabel={showChart}>
          <SkeletonGroup label={t('campaignDetail.performance.loading')} className="flex flex-col">
            {[0, 1, 2].map((index) => (
              <div key={index} className="grid grid-cols-[1.5rem_2.25rem_minmax(0,1fr)] items-center gap-x-3 py-3">
                <Skeleton className="h-4 w-3" />
                <Skeleton className="size-9" />
                <div className="flex flex-col gap-1.5">
                  <Skeleton className="h-4 w-2/3" />
                  <Skeleton className="h-2 w-full rounded-full" />
                  <Skeleton className="h-3 w-1/3" />
                </div>
              </div>
            ))}
          </SkeletonGroup>
        </ChartCard>
      );
    }
    if (status === 'error' || !data) {
      return (
        <ChartCard id={ENTRIES_ID} title={entriesTitle} description={subtitle} showTableLabel={showTable} showChartLabel={showChart}>
          {/* The first card already announced the failure. */}
          {errorContent(false)}
        </ChartCard>
      );
    }
    if (entries.length === 0) {
      return (
        <ChartCard id={ENTRIES_ID} title={entriesTitle} description={subtitle} showTableLabel={showTable} showChartLabel={showChart}>
          <EmptyState
            icon={faListCheck}
            title={t('campaignDetail.entries.empty')}
            action={(
              <Button asChild variant="outline" size="sm" leftIcon={<FontAwesomeIcon icon={faPlus} aria-hidden="true" />}>
                <Link to={`/campaigns/${campaignId}/edit`}>{t('campaignDetail.entries.add')}</Link>
              </Button>
            )}
          />
        </ChartCard>
      );
    }

    const noneYet = entries.every((entry) => entry.completions <= 0);
    return (
      <ChartCard
        id={ENTRIES_ID}
        title={entriesTitle}
        description={subtitle}
        showTableLabel={showTable}
        showChartLabel={showChart}
        chart={(
          <>
            {noneYet && <p className="mb-2 text-sm text-muted-foreground">{t('campaignDetail.entries.noneYet')}</p>}
            <RankedBarList
              entries={entries}
              labels={{
                list: entriesTitle,
                completions: (count) => t('campaignDetail.entries.completions', { count, total: formatCount(count, locale) }),
                none: t('campaignDetail.entries.none'),
                detail: detailText,
                top: t('campaignDetail.entries.top'),
                row: rowText,
              }}
            />
          </>
        )}
        renderTable={({ id, visible }) => (
          <ChartDataTable
            id={id}
            visible={visible}
            caption={`${entriesTitle}. ${subtitle}`}
            rows={entries}
            rowKey={(entry) => entry.entryId}
            columns={[
              {
                key: 'title',
                header: t('campaignDetail.entries.colTask'),
                rowHeader: true,
                cell: (entry) => (
                  <span className="flex flex-col">
                    <span>{entry.title}</span>
                    {typeName(entry.entryType) && (
                      <span className="text-xs font-normal text-muted-foreground">{typeName(entry.entryType)}</span>
                    )}
                  </span>
                ),
              },
              {
                key: 'completions',
                header: t('campaignDetail.entries.colCompletions'),
                numeric: true,
                cell: (entry) => formatCount(entry.completions, locale),
              },
              {
                key: 'points',
                header: t('campaignDetail.entries.colPoints'),
                numeric: true,
                cell: (entry) => formatCount(entry.points, locale),
              },
              {
                key: 'participants',
                header: t('campaignDetail.entries.colParticipants'),
                numeric: true,
                cell: (entry) => formatCount(entry.participants, locale),
              },
            ]}
          />
        )}
      />
    );
  };

  return (
    <>
      {renderDaily()}
      {renderEntries()}
    </>
  );
};

export default PerformanceSection;
