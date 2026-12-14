import { forwardRef } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faCircleCheck } from '@fortawesome/free-solid-svg-icons';
import type { PaymentCheckout, PlanInfo, SubscriptionInfo } from '../../../types/billing';
import { Button } from '../../../Components/ui';
import { PlanFeatureList } from '../../../Components/billing/PlanFeatureList';
import { formatBrl, planName } from '../../../Components/billing/planFormat';
import { formatBillingDate } from '../../../Components/billing/billingFormat';
import { ACCOUNT_PLAN_URL } from '../../../Components/billing/OrderPaymentView';

export interface DoneStepProps {
  plan: PlanInfo;
  order: PaymentCheckout | null;
  subscription: SubscriptionInfo | null;
}

/**
 * Step 5 "Conclusão" (docs/design/payment-wizard.md §6.5): the new plan, the amount paid, the next
 * renewal, what was unlocked, "Ir para o painel" and "Ver meu plano". No "Voltar".
 */
export const DoneStep = forwardRef<HTMLHeadingElement, DoneStepProps>(({ plan, order, subscription }, ref) => {
  const { t, i18n } = useTranslation();
  const name = planName(t, plan.key, plan.name);
  const renews = formatBillingDate(subscription?.planKey === plan.key ? subscription.planRenewsAt : null, i18n.language);

  return (
    <section aria-labelledby="wizard-step-title" className="flex flex-col gap-5 rounded-xl border border-border bg-card p-5 md:p-6" data-testid="wizard-done">
      <div role="status" className="flex flex-col items-center gap-3 rounded-lg bg-success-subtle p-6 text-center">
        <FontAwesomeIcon icon={faCircleCheck} aria-hidden="true" className="text-4xl text-success" />
        <h2 id="wizard-step-title" ref={ref} tabIndex={-1} className="font-display text-2xl font-bold outline-none">
          {t('billing.wizard.done.title')}
        </h2>
        <p>{t('billing.wizard.done.text', { plan: name })}</p>
      </div>

      <dl className="grid gap-3 text-sm sm:grid-cols-2">
        {order && (
          <div className="rounded-lg bg-surface-2 p-3">
            <dt className="text-muted-foreground">{t('billing.wizard.done.amount')}</dt>
            <dd className="font-display text-lg font-semibold tabular-nums">{formatBrl(order.amount)}</dd>
          </div>
        )}
        {renews && (
          <div className="rounded-lg bg-surface-2 p-3">
            <dt className="text-muted-foreground">{t('billing.wizard.done.renews')}</dt>
            <dd className="font-display text-lg font-semibold tabular-nums">{renews}</dd>
          </div>
        )}
      </dl>

      {order?.cardSaved && <p className="text-sm text-muted-foreground">{order.cardSavedMessage ?? t('billing.card.saved')}</p>}

      <div className="flex flex-col gap-2">
        <h3 className="text-sm font-semibold">{t('billing.wizard.done.unlocked')}</h3>
        <PlanFeatureList limits={plan.limits} />
      </div>

      <div className="flex flex-col-reverse gap-3 border-t border-border pt-5 sm:flex-row sm:justify-end">
        <Button asChild variant="outline">
          <Link to={ACCOUNT_PLAN_URL}>{t('billing.wizard.done.plan')}</Link>
        </Button>
        <Button asChild variant="primary" size="lg">
          <Link to="/admin">{t('billing.wizard.done.dashboard')}</Link>
        </Button>
      </div>
    </section>
  );
});
DoneStep.displayName = 'DoneStep';

export default DoneStep;
