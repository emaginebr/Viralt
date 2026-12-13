import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faBullhorn,
  faGaugeHigh,
  faStore,
  faTriangleExclamation,
  faUserGroup,
  type IconDefinition,
} from '@fortawesome/free-solid-svg-icons';
import { PLAN_KEYS, type PlanInfo, type PlanKey, type SubscriptionInfo } from '../../types/billing';
import { Card, cn, focusRing } from '../../Components/ui';
import { planName, planRank } from '../../Components/billing/planFormat';
import { blockTitleClasses } from './planPageUtils';

type UsageKey = 'campaigns' | 'brands' | 'members';

interface UsageRow {
  key: UsageKey;
  current: number;
  /** null = unlimited; 0 = not included. */
  max: number | null;
}

const ICONS: Record<UsageKey, IconDefinition> = {
  campaigns: faBullhorn,
  brands: faStore,
  members: faUserGroup,
};

const linkClasses = cn(
  'inline-flex min-h-11 items-center self-start rounded-sm text-sm font-semibold text-link underline-offset-4 hover:text-link-hover hover:underline',
  focusRing,
);

/** First plan above the current one that includes a team (for "Disponível a partir do …"). */
const firstPlanWithTeam = (plans: PlanInfo[], current: PlanKey): PlanKey | null =>
  PLAN_KEYS.find((key) => planRank(key) > planRank(current) && plans.some((plan) => plan.key === key && plan.limits.team)) ?? null;

/** One usage tile (docs/design/account-plan.md §4.4): the text says the state, the color only repeats it. */
const UsageTile = ({ row, availableFrom, onOpenPlans }: {
  row: UsageRow;
  availableFrom: PlanKey | null;
  onOpenPlans: (plan: PlanKey | null) => void;
}) => {
  const { t } = useTranslation();
  const label = t(`billing.account.usage.${row.key}`);
  const unlimited = row.max === null;
  const notIncluded = row.max === 0;
  const max = row.max ?? 0;
  const atLimit = !unlimited && !notIncluded && row.current >= max;
  const ratio = !unlimited && !notIncluded ? row.current / Math.max(1, max) : 0;
  const nearLimit = !atLimit && ratio >= 0.8;
  const percent = Math.min(100, Math.round(ratio * 100));
  const remaining = Math.max(0, max - row.current);
  const valueText = atLimit
    ? t('billing.account.usage.valueAtLimit', { current: row.current, max })
    : t('billing.account.usage.of', { current: row.current, max });

  let status;
  if (notIncluded) {
    status = (
      <button type="button" className={linkClasses} onClick={() => onOpenPlans(availableFrom)}>
        {availableFrom
          ? t('billing.account.usage.availableFrom', { plan: planName(t, availableFrom) })
          : t('billing.account.usage.notIncluded')}
      </button>
    );
  } else if (unlimited) {
    status = <p className="text-sm text-muted-foreground">{t('billing.account.usage.unlimitedHint')}</p>;
  } else if (atLimit) {
    status = (
      <p className="flex items-center gap-1.5 text-sm font-semibold text-warning">
        <FontAwesomeIcon icon={faTriangleExclamation} aria-hidden="true" />
        {t('billing.account.usage.atLimit')}
      </p>
    );
  } else if (nearLimit) {
    status = (
      <p className="flex items-center gap-1.5 text-sm font-semibold text-warning">
        <FontAwesomeIcon icon={faGaugeHigh} aria-hidden="true" />
        {t('billing.account.usage.remaining', { count: remaining })}
      </p>
    );
  } else {
    status = <p className="text-sm text-muted-foreground">{t('billing.account.usage.remaining', { count: remaining })}</p>;
  }

  return (
    <li
      className="flex flex-col gap-2 rounded-md border border-border p-4"
      data-testid={`usage-${row.key}`}
      data-state={notIncluded ? 'not-included' : unlimited ? 'unlimited' : atLimit ? 'at-limit' : nearLimit ? 'near-limit' : 'ok'}
    >
      <p className="flex items-center gap-2 text-sm font-semibold">
        <FontAwesomeIcon icon={ICONS[row.key]} aria-hidden="true" className="text-muted-foreground" />
        {label}
      </p>
      <p className="flex items-baseline gap-1.5">
        <span className="font-display text-3xl font-semibold tabular-nums">{notIncluded ? '—' : row.current}</span>
        <span className="text-sm text-muted-foreground tabular-nums">
          {notIncluded
            ? t('billing.account.usage.notIncludedLabel')
            : unlimited
              ? t('billing.account.usage.unlimitedLabel')
              : t('billing.account.usage.ofMax', { max })}
        </span>
      </p>
      {unlimited || notIncluded ? (
        <div className="h-2 rounded-full bg-surface-2" aria-hidden="true" />
      ) : (
        <div
          role="progressbar"
          aria-label={label}
          aria-valuemin={0}
          aria-valuemax={max}
          aria-valuenow={Math.min(row.current, max)}
          aria-valuetext={valueText}
          className="h-2 overflow-hidden rounded-full bg-surface-2"
        >
          <div
            className={cn('h-full rounded-full', atLimit || nearLimit ? 'bg-warning' : 'bg-primary')}
            style={{ width: `${percent}%` }}
          />
        </div>
      )}
      {status}
    </li>
  );
};

export interface UsageCardProps {
  subscription: SubscriptionInfo;
  plans: PlanInfo[];
  /** Opens the plan change modal (optionally preselecting a plan). */
  onOpenPlans: (plan: PlanKey | null) => void;
}

/** "Uso do plano" (docs/design/account-plan.md §4.4): three tiles with usage × limits. */
export const UsageCard = ({ subscription, plans, onOpenPlans }: UsageCardProps) => {
  const { t } = useTranslation();
  const rows: UsageRow[] = [
    { key: 'campaigns', current: subscription.usage.campaigns, max: subscription.limits.campaigns },
    { key: 'brands', current: subscription.usage.brands, max: subscription.limits.brands },
    { key: 'members', current: subscription.usage.members, max: subscription.limits.team ? null : 0 },
  ];
  const anyAtLimit = rows.some((row) => row.max !== null && row.max !== 0 && row.current >= row.max);
  const teamFrom = firstPlanWithTeam(plans, subscription.planKey);

  return (
    <Card as="section" aria-labelledby="usage-title" className="flex flex-col gap-4 p-5 md:p-6 lg:col-span-7">
      <div className="flex flex-wrap items-center justify-between gap-x-3">
        <h2 id="usage-title" className={blockTitleClasses}>{t('billing.account.usage.title')}</h2>
        {anyAtLimit && (
          <button type="button" className={linkClasses} onClick={() => onOpenPlans(null)}>
            {t('billing.account.usage.raiseLimits')}
          </button>
        )}
      </div>
      <ul className="grid gap-3 sm:grid-cols-3">
        {rows.map((row) => (
          <UsageTile key={row.key} row={row} availableFrom={row.key === 'members' ? teamFrom : null} onOpenPlans={onOpenPlans} />
        ))}
      </ul>
    </Card>
  );
};

export default UsageCard;
