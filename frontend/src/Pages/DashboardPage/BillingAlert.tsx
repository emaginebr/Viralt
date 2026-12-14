import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Alert, Button } from '../../Components/ui';
import { planName } from '../../Components/billing/planFormat';
import { formatBillingDate, isRenewalDue } from '../../Components/billing/billingFormat';
import type { SubscriptionInfo } from '../../types/billing';

export type BillingAlertKind = 'overdue' | 'renewalDue' | 'pending';

/**
 * Pending/overdue charge of the account (FR-017); null when nothing needs action. A renewal due
 * soon is a reminder (`renewalDue`, feature 019), never "Pagamento pendente"; an upcoming renewal
 * does not come in `pendingOrderId` and raises no alert at all.
 */
export const billingAlertKind = (subscription: SubscriptionInfo | null): BillingAlertKind | null => {
  if (!subscription) return null;
  if (subscription.overdue || subscription.status === 'overdue') return 'overdue';
  if (isRenewalDue(subscription)) return 'renewalDue';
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

  if (kind === 'renewalDue') {
    const date = formatBillingDate(subscription.nextDueDate, i18n.language);
    return (
      <Alert
        variant="info"
        announce={false}
        title={date ? t('dashboard.billing.renewalDue.title', { date }) : t('dashboard.billing.renewalDue.titleNoDate')}
        action={(
          <Button asChild size="sm">
            <Link to={to}>{t('dashboard.billing.renewalDue.cta')}</Link>
          </Button>
        )}
      >
        {t('dashboard.billing.renewalDue.text', { plan })}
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
