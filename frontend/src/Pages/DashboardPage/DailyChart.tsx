import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faChartColumn } from '@fortawesome/free-solid-svg-icons';
import ChartCard from '../../Components/charts/ChartCard';
import ChartDataTable from '../../Components/charts/ChartDataTable';
import DailyBarChart, { formatCount, formatDayDate, formatDayLong } from '../../Components/charts/DailyBarChart';
import type { DashboardOverview } from '../../types/dashboard';

const DAILY_ID = 'dashboard-daily';

export interface DailyChartProps {
  overview: DashboardOverview;
}

/**
 * "Novos participantes por dia" of every readable campaign (docs/design/dashboard.md §6.3): the
 * feature 015 bar chart with its equivalent table ("Ver como tabela"); a period with only zeros shows
 * a short empty message instead of the chart.
 */
export const DailyChart = ({ overview }: DailyChartProps) => {
  const { t, i18n } = useTranslation();
  const locale = i18n.language;
  const daily = overview.daily;
  const title = t('dashboard.chart.title');
  const showTable = t('dashboard.chart.table');
  const showChart = t('dashboard.chart.chart');
  const hasData = daily.some((day) => day.registrations > 0);

  const description = (
    <>
      <span>{t('dashboard.chart.desc', { days: overview.days })}</span>
      {hasData && daily.length > 0 && (
        <span>
          {t('dashboard.chart.range', {
            from: formatDayDate(overview.from || daily[0].date, locale),
            to: formatDayDate(overview.to || daily[daily.length - 1].date, locale),
            timezone: overview.timezone,
          })}
        </span>
      )}
    </>
  );

  if (!hasData) {
    return (
      <ChartCard id={DAILY_ID} title={title} description={description} showTableLabel={showTable} showChartLabel={showChart}>
        <p className="flex min-h-32 items-center justify-center gap-2 py-8 text-center text-muted-foreground" data-testid="dashboard-daily-empty">
          <FontAwesomeIcon icon={faChartColumn} aria-hidden="true" />
          {t('dashboard.chart.empty', { days: overview.days })}
        </p>
      </ChartCard>
    );
  }

  const barText = (longDate: string, count: number) =>
    t('campaignDetail.daily.bar', { count, total: formatCount(count, locale), date: longDate });

  return (
    <ChartCard
      id={DAILY_ID}
      title={title}
      description={description}
      showTableLabel={showTable}
      showChartLabel={showChart}
      chart={(
        <DailyBarChart
          data={daily}
          locale={locale}
          idPrefix={`${DAILY_ID}-`}
          labels={{ list: title, bar: barText, bestSuffix: t('campaignDetail.daily.bestSuffix') }}
        />
      )}
      renderTable={({ id, visible }) => (
        <ChartDataTable
          id={id}
          visible={visible}
          caption={`${title}. ${t('dashboard.chart.desc', { days: overview.days })}`}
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
              header: t('dashboard.chart.colNew'),
              numeric: true,
              cell: (day) => formatCount(day.registrations, locale),
            },
          ]}
        />
      )}
    />
  );
};

export default DailyChart;
