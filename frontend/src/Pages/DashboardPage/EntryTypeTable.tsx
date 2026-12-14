import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faListCheck } from '@fortawesome/free-solid-svg-icons';
import { Card, Table, type TableColumn } from '../../Components/ui';
import { getEntryAction } from '../../Services/entryActionCatalog';
import type { DashboardEntryTypePerformance, DashboardOverview } from '../../types/dashboard';
import { formatFull } from './dashboardFormat';

export interface EntryTypeTableProps {
  overview: DashboardOverview;
}

/**
 * "Desempenho por tipo de tarefa" (docs/design/dashboard.md §6.5): approved completions, points,
 * distinct participants and campaigns per entry action type. Table from `md`, cards below (no
 * horizontal scroll). The type name comes from `entryActionCatalog`.
 */
export const EntryTypeTable = ({ overview }: EntryTypeTableProps) => {
  const { t, i18n } = useTranslation();
  const locale = i18n.language;
  const titleId = 'dashboard-types-title';
  const rows = [...overview.entryTypes].sort((a, b) => b.completions - a.completions || b.points - a.points);

  const typeName = (entryType: number): string => {
    const action = getEntryAction(entryType);
    return action ? t(`entryActions.${action.key}.name`) : t('dashboard.types.unknown', { type: entryType });
  };

  const typeCell = (row: DashboardEntryTypePerformance) => {
    const action = getEntryAction(row.entryType);
    return (
      <span className="flex items-center gap-2">
        {action && <FontAwesomeIcon icon={action.icon} fixedWidth aria-hidden="true" className="text-muted-foreground" />}
        <span>{typeName(row.entryType)}</span>
      </span>
    );
  };

  const metrics: { key: keyof Omit<DashboardEntryTypePerformance, 'entryType'>; label: string }[] = [
    { key: 'completions', label: t('dashboard.types.completions') },
    { key: 'points', label: t('dashboard.types.points') },
    { key: 'participants', label: t('dashboard.types.participants') },
    { key: 'campaigns', label: t('dashboard.types.campaigns') },
  ];

  const columns: TableColumn<DashboardEntryTypePerformance>[] = [
    { key: 'entryType', header: t('dashboard.types.task'), rowHeader: true, accessor: typeCell },
    ...metrics.map((metric) => ({
      key: metric.key,
      header: metric.label,
      numeric: true,
      accessor: (row: DashboardEntryTypePerformance) => formatFull(row[metric.key], locale),
    })),
  ];

  let body;
  if (rows.length === 0) {
    body = (
      <div className="flex flex-col items-center gap-1 py-8 text-center" data-testid="dashboard-types-empty">
        <FontAwesomeIcon icon={faListCheck} aria-hidden="true" className="text-2xl text-muted-foreground" />
        <p className="font-semibold text-foreground">{t('dashboard.types.empty')}</p>
        {overview.totals.campaigns === 0 && <p className="text-sm text-muted-foreground">{t('dashboard.types.hint')}</p>}
      </div>
    );
  } else {
    body = (
      <>
        <div className="hidden md:block">
          <Table
            columns={columns}
            rows={rows}
            rowKey={(row) => row.entryType}
            caption={`${t('dashboard.types.title')}. ${t('dashboard.types.desc', { days: overview.days })}`}
          />
        </div>
        <ul className="flex flex-col gap-3 md:hidden" data-testid="dashboard-types-cards">
          {rows.map((row) => (
            <li key={row.entryType} className="rounded-md border border-border p-3">
              <p className="font-semibold text-foreground">{typeCell(row)}</p>
              <dl className="mt-2 grid grid-cols-2 gap-x-4 gap-y-2">
                {metrics.map((metric) => (
                  <div key={metric.key}>
                    <dt className="text-xs text-muted-foreground">{metric.label}</dt>
                    <dd className="font-semibold tabular-nums text-foreground">{formatFull(row[metric.key], locale)}</dd>
                  </div>
                ))}
              </dl>
            </li>
          ))}
        </ul>
      </>
    );
  }

  return (
    <Card as="section" aria-labelledby={titleId} className="p-5" data-testid="dashboard-types">
      <h3 id={titleId} className="font-display text-lg font-semibold">{t('dashboard.types.title')}</h3>
      <p className="mb-4 text-sm text-muted-foreground">{t('dashboard.types.desc', { days: overview.days })}</p>
      {body}
    </Card>
  );
};

export default EntryTypeTable;
