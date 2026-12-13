import { useTranslation } from 'react-i18next';
import type { PlanKey, SubscriptionInfo } from '../../types/billing';
import { Badge, Button, Card, CardContent, CardFooter, cn } from '../../Components/ui';
import { formatBrl, planName } from '../../Components/billing/planFormat';
import { formatBillingDate, subscriptionBadge } from '../../Components/billing/billingFormat';

export interface PlanSummaryCardProps {
  subscription: SubscriptionInfo;
  /** Monthly price of the effective plan (catalog); null when unknown. */
  price: number | null;
  onChangePlan: () => void;
  onCancel: () => void;
  canceling?: boolean;
}

interface UsageRow {
  key: 'campaigns' | 'brands' | 'members';
  current: number;
  /** null = unlimited; 0 = not included. */
  max: number | null;
}

/** One usage bar (docs/design/pricing.md §3.4): text says the state, the bar only repeats it. */
const UsageBar = ({ row }: { row: UsageRow }) => {
  const { t } = useTranslation();
  const label = t(`billing.account.usage.${row.key}`);
  const unlimited = row.max === null;
  const notIncluded = row.max === 0;
  const atLimit = !unlimited && !notIncluded && row.current >= (row.max ?? 0);
  const percent = unlimited || notIncluded ? 0 : Math.min(100, Math.round((row.current / Math.max(1, row.max ?? 1)) * 100));
  const value = unlimited
    ? t('billing.account.usage.unlimited', { current: row.current })
    : notIncluded
      ? t('billing.account.usage.notIncluded')
      : t('billing.account.usage.of', { current: row.current, max: row.max });

  return (
    <li className="flex flex-col gap-1.5" data-testid={`usage-${row.key}`}>
      <div className="flex items-center justify-between gap-3 text-sm">
        <span className="font-semibold">{label}</span>
        <span className="flex items-center gap-2 tabular-nums text-muted-foreground">
          {value}
          {atLimit && <Badge variant="warning">{t('billing.account.usage.atLimit')}</Badge>}
        </span>
      </div>
      {!unlimited && !notIncluded && (
        <div
          role="progressbar"
          aria-label={label}
          aria-valuemin={0}
          aria-valuemax={row.max ?? 0}
          aria-valuenow={Math.min(row.current, row.max ?? 0)}
          aria-valuetext={value}
          className="h-2 overflow-hidden rounded-full bg-surface-2"
        >
          <div className={cn('h-full rounded-full', atLimit ? 'bg-warning' : 'bg-primary')} style={{ width: `${percent}%` }} />
        </div>
      )}
    </li>
  );
};

/** Card "Seu plano" (docs/design/pricing.md §3.3–§3.4): plan, status, renewal and usage × limits. */
export const PlanSummaryCard = ({ subscription, price, onChangePlan, onCancel, canceling = false }: PlanSummaryCardProps) => {
  const { t, i18n } = useTranslation();
  const name = planName(t, subscription.planKey);
  const badge = subscriptionBadge(subscription);
  const isFree = subscription.planKey === 'free';
  const renews = formatBillingDate(subscription.planRenewsAt, i18n.language);
  const canCancel = !isFree && !subscription.cancelAtPeriodEnd;

  const rows: UsageRow[] = [
    { key: 'campaigns', current: subscription.usage.campaigns, max: subscription.limits.campaigns },
    { key: 'brands', current: subscription.usage.brands, max: subscription.limits.brands },
    { key: 'members', current: subscription.usage.members, max: subscription.limits.team ? null : 0 },
  ];

  const priceLine = isFree
    ? t('billing.account.freeLine')
    : [
      price !== null ? t('billing.account.pricePerMonth', { price: formatBrl(price) }) : null,
      renews ? (subscription.cancelAtPeriodEnd
        ? t('billing.account.validUntil', { date: renews })
        : t('billing.account.renewsOn', { date: renews })) : null,
    ].filter(Boolean).join(' · ');

  return (
    <Card as="section" aria-labelledby="plan-summary-title">
      <CardContent className="flex flex-col gap-6">
        <div className="flex flex-col gap-1">
          <p className="text-sm font-semibold text-muted-foreground">{t('billing.account.currentPlan')}</p>
          <div className="flex flex-wrap items-center gap-3">
            <h2 id="plan-summary-title" className="font-display text-3xl font-bold">{name}</h2>
            {badge && <Badge variant={badge.variant}>{t(`billing.account.status.${badge.key}`)}</Badge>}
          </div>
          <p className="tabular-nums text-muted-foreground">{priceLine}</p>
        </div>

        <div>
          <h3 className="mb-3 text-sm font-semibold">{t('billing.account.usage.title')}</h3>
          <ul className="flex flex-col gap-4">
            {rows.map((row) => <UsageBar key={row.key} row={row} />)}
          </ul>
        </div>
      </CardContent>
      <CardFooter className="flex flex-wrap gap-3">
        <Button variant="secondary" onClick={onChangePlan}>{t('billing.account.changePlan')}</Button>
        {canCancel && (
          <Button variant="ghost" onClick={onCancel} loading={canceling}>{t('billing.account.cancel')}</Button>
        )}
      </CardFooter>
    </Card>
  );
};

/** Price of a plan in the catalog (null when unknown). */
export const priceOf = (plans: { key: PlanKey; price: number }[], key: PlanKey): number | null =>
  plans.find((plan) => plan.key === key)?.price ?? null;

export default PlanSummaryCard;
