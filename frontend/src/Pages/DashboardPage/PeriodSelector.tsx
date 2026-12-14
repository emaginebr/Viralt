import { useTranslation } from 'react-i18next';
import { cn, focusRing } from '../../Components/ui';
import { DASHBOARD_PERIODS, type DashboardPeriod } from '../../types/dashboard';

export interface PeriodSelectorProps {
  value: DashboardPeriod;
  onChange: (period: DashboardPeriod) => void;
  disabled?: boolean;
}

/** Segmented 7 / 30 / 90 days control with `aria-pressed` (docs/design/dashboard.md §6.1). */
export const PeriodSelector = ({ value, onChange, disabled = false }: PeriodSelectorProps) => {
  const { t } = useTranslation();
  return (
    <div role="group" aria-label={t('dashboard.stats.period')} className="inline-flex rounded-md border border-border bg-surface p-1">
      {DASHBOARD_PERIODS.map((period) => {
        const active = period === value;
        return (
          <button
            key={period}
            type="button"
            aria-pressed={active}
            disabled={disabled && !active}
            onClick={() => { if (!active) onChange(period); }}
            className={cn(
              'min-h-11 rounded-sm px-3 text-sm font-semibold tabular-nums transition-colors duration-150',
              active ? 'bg-primary text-primary-foreground' : 'text-muted-foreground hover:bg-surface-2 hover:text-foreground',
              focusRing,
            )}
          >
            {t('dashboard.stats.days', { count: period })}
          </button>
        );
      })}
    </div>
  );
};

export default PeriodSelector;
