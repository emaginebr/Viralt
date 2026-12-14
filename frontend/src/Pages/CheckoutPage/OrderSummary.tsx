import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faLock } from '@fortawesome/free-solid-svg-icons';
import type { PlanInfo, PlanPreviewInfo } from '../../types/billing';
import { Badge, Button, Card, SkeletonText } from '../../Components/ui';
import { formatBrl, planName } from '../../Components/billing/planFormat';
import { formatBillingDate } from '../../Components/billing/billingFormat';

export interface OrderSummaryProps {
  plan: PlanInfo;
  preview: PlanPreviewInfo | null;
  loading: boolean;
  /** "Forma de pagamento" line (after step 3): "Visa •••• 4242", "PIX", "Boleto". */
  methodLabel?: string | null;
  /** "Pagador" line (after step 2). */
  payerName?: string | null;
  /** Takes the user back to the payer step (only before the charge exists). */
  onEditPayer?: () => void;
}

/**
 * "Resumo do pedido" (docs/design/payment-wizard.md §4): side card from `lg` (sticky), collapsed in
 * one line above the panel below `lg` with a native `<details>` "Ver detalhes" (not a modal).
 */
export const OrderSummary = ({ plan, preview, loading, methodLabel, payerName, onEditPayer }: OrderSummaryProps) => {
  const { t, i18n } = useTranslation();
  const name = planName(t, plan.key, plan.name);
  const listAmount = preview?.listAmount ?? plan.price;
  const total = preview?.totalAmount ?? plan.price;
  const nextDate = formatBillingDate(preview?.nextChargeDate, i18n.language);
  const nextAmount = preview?.nextChargeAmount ?? plan.price;

  const lines = (testId?: string): ReactNode => (loading ? (
    <SkeletonText lines={3} />
  ) : (
    <dl className="flex flex-col gap-2 text-sm tabular-nums" data-testid={testId}>
      <div className="flex justify-between gap-4">
        <dt className="text-muted-foreground">{t('billing.wizard.summary.price')}</dt>
        <dd>{formatBrl(listAmount)}</dd>
      </div>
      {preview && preview.prorationCredit > 0 && (
        <div className="flex justify-between gap-4">
          <dt className="text-muted-foreground">{t('billing.wizard.summary.credit')}</dt>
          <dd className="text-success">−{formatBrl(preview.prorationCredit)}</dd>
        </div>
      )}
      {payerName && (
        <div className="flex items-center justify-between gap-4">
          <dt className="text-muted-foreground">{t('billing.wizard.summary.payer')}</dt>
          <dd className="flex items-center gap-1 text-right">
            {payerName}
            {onEditPayer && (
              <Button variant="ghost" size="sm" className="min-h-8 px-2" onClick={onEditPayer}>
                {t('billing.wizard.payer.edit')}
              </Button>
            )}
          </dd>
        </div>
      )}
      {methodLabel && (
        <div className="flex justify-between gap-4">
          <dt className="text-muted-foreground">{t('billing.wizard.summary.method')}</dt>
          <dd className="text-right">{methodLabel}</dd>
        </div>
      )}
      <div className="mt-1 flex items-end justify-between gap-4 border-t border-border pt-3">
        <dt className="font-semibold">{t('billing.wizard.summary.total')}</dt>
        <dd className="font-display text-2xl font-bold">{formatBrl(total)}</dd>
      </div>
      {preview?.minimumApplied && <p className="text-xs text-muted-foreground">{t('billing.checkout.minimumApplied')}</p>}
      {nextDate && (
        <p className="text-muted-foreground">{t('billing.wizard.summary.next', { amount: formatBrl(nextAmount), date: nextDate })}</p>
      )}
    </dl>
  ));

  const secure = (
    <p className="flex items-start gap-2 text-xs text-muted-foreground">
      <FontAwesomeIcon icon={faLock} aria-hidden="true" className="mt-0.5" />
      <span>{t('billing.wizard.summary.secure')}</span>
    </p>
  );

  return (
    <>
      {/* < lg: one line (plan + total) and the details on demand. */}
      <Card className="flex flex-col gap-3 p-4 lg:hidden" data-testid="checkout-summary-compact">
        <div className="flex items-center justify-between gap-3">
          <span className="font-display text-lg font-semibold">{name}</span>
          <span className="font-display text-lg font-bold tabular-nums">{formatBrl(total)}</span>
        </div>
        <details className="text-sm">
          <summary className="cursor-pointer font-semibold text-primary">{t('billing.wizard.summary.details')}</summary>
          <div className="mt-3 flex flex-col gap-3">{lines()}{secure}</div>
        </details>
      </Card>

      {/* ≥ lg: side card. */}
      <Card as="section" aria-labelledby="checkout-summary-title" className="hidden flex-col gap-4 p-6 lg:sticky lg:top-24 lg:flex">
        <h2 id="checkout-summary-title" className="text-xs font-semibold uppercase tracking-wide text-muted-foreground">
          {t('billing.wizard.summary.title')}
        </h2>
        <div className="flex items-center justify-between gap-3">
          <span className="font-display text-xl font-semibold">{name}</span>
          <Badge variant="neutral">{t('billing.wizard.summary.monthly')}</Badge>
        </div>
        {lines('checkout-summary')}
        {secure}
      </Card>
    </>
  );
};

export default OrderSummary;
