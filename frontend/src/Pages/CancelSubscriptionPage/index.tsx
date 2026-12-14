import { useEffect, useState } from 'react';
import { Navigate, useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { useBilling } from '../../hooks/useBilling';
import { Alert, Button, SkeletonCard } from '../../Components/ui';
import { ActionPageShell } from '../../Components/billing/ActionPageShell';
import { WizardPanel } from '../../Components/billing/WizardPanel';
import { PlanChangeLists, planDiff } from '../../Components/billing/PlanChangeLists';
import { ACCOUNT_PLAN_URL } from '../../Components/billing/OrderPaymentView';
import { planName } from '../../Components/billing/planFormat';
import { formatBillingDate } from '../../Components/billing/billingFormat';
import { toBillingError } from '../../Components/billing/billingErrors';

/**
 * `/account/plan/cancel` (feature 018 T024, docs/design/payment-wizard.md §10): explains until when
 * the plan stays active and what is lost; "Cancelar assinatura" (`DELETE api/Billing/subscription`)
 * returns to "Meu plano" with a toast, "Manter meu plano" just goes back. Replaces the `useConfirm`.
 */
const CancelSubscriptionPage = () => {
  const { t, i18n } = useTranslation();
  const navigate = useNavigate();
  const { plans, subscription, subscriptionState, loadPlans, loadSubscription, cancelSubscription } = useBilling();
  const [canceling, setCanceling] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [done, setDone] = useState(false);

  useEffect(() => {
    void loadPlans();
    void loadSubscription();
  }, [loadPlans, loadSubscription]);

  const name = subscription ? planName(t, subscription.planKey) : '';
  const title = t('billing.wizard.cancel.title', { plan: name });

  if (!subscription) {
    return (
      <ActionPageShell title={title} narrow>
        {subscriptionState === 'failed' ? (
          <Alert
            variant="danger"
            title={t('billing.account.loadFailed')}
            action={<Button variant="outline" size="sm" onClick={() => { void loadSubscription(); }}>{t('billing.tryAgain')}</Button>}
          />
        ) : <SkeletonCard />}
      </ActionPageShell>
    );
  }

  // Free or already canceled: nothing to cancel.
  if (!done && (subscription.planKey === 'free' || subscription.cancelAtPeriodEnd)) return <Navigate to={ACCOUNT_PLAN_URL} replace />;

  const date = formatBillingDate(subscription.planRenewsAt, i18n.language);
  const free = plans.find((plan) => plan.key === 'free');
  const diff = free ? planDiff(t, subscription.limits, free.limits) : { lost: [], kept: [] };

  const cancel = async () => {
    setCanceling(true);
    setError(null);
    try {
      const result = await cancelSubscription();
      if (!result.sucesso) throw new Error(result.mensagem ?? t('billing.errors.genericText'));
      setDone(true);
      toast.success(t('billing.wizard.cancel.done', { date }));
      void loadSubscription();
      navigate(ACCOUNT_PLAN_URL);
    } catch (err) {
      setError(toBillingError(t, err).message);
    } finally {
      setCanceling(false);
    }
  };

  return (
    <ActionPageShell title={title} narrow>
      <WizardPanel
        title={title}
        data-testid="cancel-subscription"
        footer={(
          <div className="flex flex-col-reverse gap-3 border-t border-border pt-5 sm:flex-row sm:items-center sm:justify-between">
            <Button variant="danger" loading={canceling} onClick={() => { void cancel(); }}>
              {t('billing.wizard.cancel.confirm')}
            </Button>
            <Button variant="primary" size="lg" disabled={canceling} onClick={() => navigate(ACCOUNT_PLAN_URL)}>
              {t('billing.wizard.cancel.keepPlan')}
            </Button>
          </div>
        )}
      >
        {error && <Alert variant="danger">{error}</Alert>}
        <Alert variant="warning">{t('billing.wizard.cancel.alert', { plan: name, date })}</Alert>
        <PlanChangeLists lost={diff.lost} kept={diff.kept} />
        <p className="text-sm text-muted-foreground">{t('billing.wizard.change.nothingDeleted')}</p>
      </WizardPanel>
    </ActionPageShell>
  );
};

export default CancelSubscriptionPage;
