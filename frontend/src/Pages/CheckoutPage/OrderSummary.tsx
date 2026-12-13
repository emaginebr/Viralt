import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faLock } from '@fortawesome/free-solid-svg-icons';
import type { PlanInfo, PlanPreviewInfo } from '../../types/billing';
import { Card, SkeletonText } from '../../Components/ui';
import { formatBrl, planName } from '../../Components/billing/planFormat';
import { formatBillingDate } from '../../Components/billing/billingFormat';

export interface OrderSummaryProps {
  plan: PlanInfo;
  preview: PlanPreviewInfo | null;
  loading: boolean;
}

/** "Resumo" of the checkout (docs/design/pricing.md §4.2): price, proration credit and total today. */
export const OrderSummary = ({ plan, preview, loading }: OrderSummaryProps) => {
  const { t, i18n } = useTranslation();
  const name = planName(t, plan.key, plan.name);
  const listAmount = preview?.listAmount ?? plan.price;
  const total = preview?.totalAmount ?? plan.price;
  const nextDate = formatBillingDate(preview?.nextChargeDate, i18n.language);
  const nextAmount = preview?.nextChargeAmount ?? plan.price;

  return (
    <Card as="section" aria-labelledby="checkout-summary-title" className="flex flex-col gap-4 p-4 lg:sticky lg:top-24 lg:p-6">
      <div className="flex items-baseline justify-between gap-3">
        <h2 id="checkout-summary-title" className="font-display text-xl font-bold">{t('billing.checkout.summaryTitle', { plan: name })}</h2>
        <span className="text-sm text-muted-foreground">{t('billing.checkout.monthly')}</span>
      </div>
      {loading ? (
        <SkeletonText lines={3} />
      ) : (
        <dl className="flex flex-col gap-2 text-sm tabular-nums" data-testid="checkout-summary">
          <div className="flex justify-between gap-4">
            <dt className="text-muted-foreground">{t('billing.checkout.listPrice')}</dt>
            <dd>{formatBrl(listAmount)}</dd>
          </div>
          {preview && preview.prorationCredit > 0 && (
            <div className="flex justify-between gap-4">
              <dt className="text-muted-foreground">{t('billing.checkout.prorationCredit', { count: preview.prorationDays })}</dt>
              <dd className="text-success">−{formatBrl(preview.prorationCredit)}</dd>
            </div>
          )}
          <div className="mt-1 flex items-end justify-between gap-4 border-t border-border pt-3">
            <dt className="font-semibold">{t('billing.checkout.totalToday')}</dt>
            <dd className="font-display text-2xl font-bold">{formatBrl(total)}</dd>
          </div>
          {preview?.minimumApplied && <p className="text-xs text-muted-foreground">{t('billing.checkout.minimumApplied')}</p>}
          {nextDate && (
            <p className="text-muted-foreground">{t('billing.checkout.nextCharge', { amount: formatBrl(nextAmount), date: nextDate })}</p>
          )}
        </dl>
      )}
      <p className="flex items-start gap-2 text-xs text-muted-foreground">
        <FontAwesomeIcon icon={faLock} aria-hidden="true" className="mt-0.5" />
        <span>{t('billing.checkout.secureNote')}</span>
      </p>
    </Card>
  );
};

export default OrderSummary;
