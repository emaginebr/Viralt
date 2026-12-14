import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Alert, Button } from '../../Components/ui';
import { planName } from '../../Components/billing/planFormat';
import { formatBillingDate } from '../../Components/billing/billingFormat';
import type { SubscriptionInfo } from '../../types/billing';

/** Pending/overdue charge of the account (FR-017); null when nothing needs action. */
export const billingAlertKind = (subscription: SubscriptionInfo | null): 'overdue' | 'pending' | null => {
  if (!subscription) return null;
  if (subscription.overdue || subscription.status === 'overdue') return 'overdue';
  if (subscription.status === 'pending' || subscription.pendingOrderId !== null) return 'pending';
  return null;
};

export interface BillingAlertProps {
  subscription: SubscriptionInfo | null;
}

/**
 * Charge alert of the dashboard (docs/design/dashboard.md §3): overdue > pending. The action always
 * goes to the checkout wizard of the pending order (`/account/plan/checkout?order={id}`), never a
 * modal; without a readable order it goes to the plan page.
 */
export const BillingAlert = ({ subscription }: BillingAlertProps) => {
  const { t, i18n } = useTranslation();
  const kind = billingAlertKind(subscription);
  if (!subscription || !kind) return null;

  const orderId = subscription.pendingOrderId;
  const to = orderId !== null ? `/account/plan/checkout?order=${orderId}` : '/account/plan';
  const plan = planName(t, subscription.planKey);

  if (kind === 'overdue') {
    const date = formatBillingDate(subscription.nextDueDate ?? subscription.planRenewsAt, i18n.language);
    return (
      <Alert
        variant="danger"
        announce={false}
        title={t('dashboard.billing.overdue.title')}
        action={(
          <Button asChild size="sm">
            <Link to={to}>{orderId !== null ? t('dashboard.billing.overdue.cta') : t('dashboard.billing.pending.plan')}</Link>
          </Button>
        )}
      >
        {date
          ? t('dashboard.billing.overdue.text', { date, plan })
          : t('dashboard.billing.overdue.textNoDate', { plan })}
      </Alert>
    );
  }

  const isFree = subscription.planKey === 'free';
  return (
    <Alert
      variant="warning"
      title={t('dashboard.billing.pending.title')}
      action={(
        <Button asChild size="sm" variant={orderId !== null ? 'primary' : 'outline'}>
          <Link to={to}>{orderId !== null ? t('dashboard.billing.pending.cta') : t('dashboard.billing.pending.plan')}</Link>
        </Button>
      )}
    >
      {isFree ? t('dashboard.billing.pending.textNoPlan') : t('dashboard.billing.pending.text', { plan })}
    </Alert>
  );
};

export default BillingAlert;
