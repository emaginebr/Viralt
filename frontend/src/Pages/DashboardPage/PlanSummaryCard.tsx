import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faArrowUp, faCircleCheck, faCircleExclamation, faFlagCheckered, faHourglassHalf, faRotate, faStar,
} from '@fortawesome/free-solid-svg-icons';
import { Badge, Button, Card, Skeleton, SkeletonGroup, type BadgeVariant } from '../../Components/ui';
import { formatBrl, planName, priceOf } from '../../Components/billing/planFormat';
import { formatBillingDate } from '../../Components/billing/billingFormat';
import type { PlanInfo, SubscriptionInfo } from '../../types/billing';

type PlanStatusKey = 'active' | 'pending' | 'overdue' | 'canceled' | 'free';

const STATUS_BADGE: Record<PlanStatusKey, { variant: BadgeVariant; icon: typeof faStar }> = {
  active: { variant: 'success', icon: faCircleCheck },
  pending: { variant: 'info', icon: faHourglassHalf },
  overdue: { variant: 'danger', icon: faCircleExclamation },
  canceled: { variant: 'warning', icon: faFlagCheckered },
  free: { variant: 'neutral', icon: faStar },
};

/** Situation of the plan shown in the badge (docs/design/dashboard.md §4). */
export const planStatusKey = (subscription: SubscriptionInfo): PlanStatusKey => {
  if (subscription.overdue || subscription.status === 'overdue') return 'overdue';
  if (subscription.status === 'pending') return 'pending';
  if (subscription.planKey === 'free') return 'free';
  if (subscription.cancelAtPeriodEnd || subscription.status === 'canceled') return 'canceled';
  return 'active';
};

export const eyebrowClasses = 'text-xs font-semibold uppercase tracking-wide text-muted-foreground';

export interface PlanSummaryCardProps {
  subscription: SubscriptionInfo | null;
  plans: readonly PlanInfo[];
  loading: boolean;
}

/** "Seu plano": name, situation, price, renewal and the plan actions (docs/design/dashboard.md §4). */
export const PlanSummaryCard = ({ subscription, plans, loading }: PlanSummaryCardProps) => {
  const { t, i18n } = useTranslation();
  const titleId = 'dashboard-plan-title';

  let body: ReactNode;
  if (loading || !subscription) {
    body = (
      <SkeletonGroup label={t('dashboard.welcome.loading')} className="mt-3 flex flex-col gap-3">
        <Skeleton className="h-7 w-40" />
        <Skeleton className="h-4 w-56" />
        <div className="flex gap-3">
          <Skeleton className="h-11 w-36" />
          <Skeleton className="h-11 w-32" />
        </div>
      </SkeletonGroup>
    );
  } else {
    const key = planStatusKey(subscription);
    const badge = STATUS_BADGE[key];
    const isFree = subscription.planKey === 'free';
    const price = priceOf(plans, subscription.planKey);
    const date = formatBillingDate(subscription.planRenewsAt, i18n.language);

    let dateLine: string | null = null;
    if (!isFree && date) {
      if (subscription.scheduledPlanKey && subscription.scheduledPlanKey !== subscription.planKey) {
        dateLine = t('dashboard.plan.switches', { plan: planName(t, subscription.scheduledPlanKey), date });
      } else if (subscription.cancelAtPeriodEnd || subscription.status === 'canceled') {
        dateLine = t('dashboard.plan.validUntil', { date });
      } else {
        dateLine = t('dashboard.plan.renews', { date });
      }
    }

    body = (
      <>
        <div className="mt-2 flex flex-wrap items-center gap-3">
          <p className="font-display text-2xl font-bold text-foreground" data-testid="dashboard-plan-name">
            {planName(t, subscription.planKey)}
          </p>
          <Badge variant={badge.variant} icon={<FontAwesomeIcon icon={badge.icon} />}>
            {t(`dashboard.plan.status.${key}`)}
          </Badge>
        </div>
        <p className="mt-1 text-muted-foreground">
          {isFree || price === null || price === 0
            ? t('dashboard.plan.free')
            : t('dashboard.plan.perMonth', { price: formatBrl(price) })}
        </p>
        {dateLine && (
          <p className="mt-2 flex items-center gap-2 text-sm tabular-nums text-foreground">
            <FontAwesomeIcon
              icon={subscription.cancelAtPeriodEnd ? faFlagCheckered : faRotate}
              className="text-muted-foreground"
              aria-hidden="true"
            />
            {dateLine}
          </p>
        )}
        <div className="mt-5 flex flex-col gap-3 sm:flex-row sm:flex-wrap">
          <Button asChild variant="outline" className="w-full sm:w-auto">
            <Link to="/account/plan">{t('dashboard.plan.manage')}</Link>
          </Button>
          {isFree && (
            <Button asChild className="w-full sm:w-auto">
              <Link to="/#planos">{t('dashboard.plan.seePlans')}</Link>
            </Button>
          )}
          {!isFree && subscription.planKey !== 'enterprise' && (
            <Button
              asChild
              className="w-full sm:w-auto"
              leftIcon={<FontAwesomeIcon icon={faArrowUp} aria-hidden="true" />}
            >
              <Link to="/account/plan/change">{t('dashboard.plan.upgrade')}</Link>
            </Button>
          )}
        </div>
      </>
    );
  }

  return (
    <Card as="section" aria-labelledby={titleId} aria-busy={loading || undefined} className="p-5 lg:col-span-5" data-testid="dashboard-plan">
      <h2 id={titleId} className={eyebrowClasses}>{t('dashboard.plan.title')}</h2>
      {body}
    </Card>
  );
};

export default PlanSummaryCard;
