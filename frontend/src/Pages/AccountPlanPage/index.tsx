import { useCallback, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router-dom';
import { toast } from 'sonner';
import { PLAN_KEYS, type BillingProfile, type PaymentCheckout, type PlanKey, type SavedCardInfo, type SubscriptionInfo } from '../../types/billing';
import { useBilling } from '../../hooks/useBilling';
import { Alert, Button, PageContainer, PageHeader, SkeletonCard, useConfirm } from '../../Components/ui';
import { planName } from '../../Components/billing/planFormat';
import { formatBillingDate } from '../../Components/billing/billingFormat';
import { toBillingError } from '../../Components/billing/billingErrors';
import { PlanSummaryCard, priceOf } from './PlanSummaryCard';
import { ChangePlanSection } from './ChangePlanSection';
import { BillingDetailsCard } from './BillingDetailsCard';
import { OrderHistory } from './OrderHistory';
import { PaymentModal } from './PaymentModal';

const toPlanKey = (value: string | null): PlanKey | null =>
  (value && (PLAN_KEYS as readonly string[]).includes(value) ? (value as PlanKey) : null);

/** Status alert of the subscription (docs/design/pricing.md §3.2): only the first one that applies. */
const StatusAlert = ({
  subscription, busy, onPay, onKeep,
}: { subscription: SubscriptionInfo; busy: boolean; onPay: (orderId: number) => void; onKeep: () => void }) => {
  const { t, i18n } = useTranslation();
  const name = planName(t, subscription.planKey);
  const until = formatBillingDate(subscription.planRenewsAt, i18n.language);

  if (subscription.overdue || subscription.status === 'overdue') {
    return (
      <Alert
        variant="danger"
        title={t('billing.account.alerts.overdueTitle')}
        action={subscription.pendingOrderId !== null ? (
          <Button variant="primary" size="sm" onClick={() => onPay(subscription.pendingOrderId as number)}>
            {t('billing.account.alerts.payNow')}
          </Button>
        ) : undefined}
      >
        {t('billing.account.alerts.overdueText', { plan: name, date: formatBillingDate(subscription.nextDueDate, i18n.language) || until })}
      </Alert>
    );
  }
  if (subscription.pendingOrderId !== null) {
    return (
      <Alert
        variant="info"
        title={t('billing.account.alerts.pendingTitle')}
        action={
          <Button variant="outline" size="sm" onClick={() => onPay(subscription.pendingOrderId as number)}>
            {t('billing.history.viewPayment')}
          </Button>
        }
      >
        {t('billing.account.alerts.pendingText')}
      </Alert>
    );
  }
  if (subscription.cancelAtPeriodEnd) {
    return (
      <Alert
        variant="info"
        title={t('billing.account.alerts.canceledTitle')}
        action={<Button variant="outline" size="sm" loading={busy} onClick={onKeep}>{t('billing.account.alerts.keep')}</Button>}
      >
        {t('billing.account.alerts.canceledText', { plan: name, date: until })}
      </Alert>
    );
  }
  if (subscription.scheduledPlanKey) {
    return (
      <Alert
        variant="info"
        title={t('billing.account.alerts.scheduledTitle', { plan: planName(t, subscription.scheduledPlanKey), date: until })}
        action={<Button variant="outline" size="sm" loading={busy} onClick={onKeep}>{t('billing.account.alerts.undo')}</Button>}
      >
        {t('billing.account.alerts.scheduledText', { plan: name })}
      </Alert>
    );
  }
  return null;
};

/**
 * `/account/plan` — "Plano e pagamentos" (feature 017, T027, docs/design/pricing.md §3): current
 * plan, usage × limits, next charge, saved card, plan change with preview, cancel with
 * confirmation and the payment history.
 */
const AccountPlanPage = () => {
  const { t, i18n } = useTranslation();
  const confirm = useConfirm();
  const [searchParams, setSearchParams] = useSearchParams();
  const {
    plans, payments, subscription, subscriptionState, loadPlans, loadSubscription,
    getSavedCard, getProfile, cancelSubscription, changePlan,
  } = useBilling();
  const requestedPlan = toPlanKey(searchParams.get('change'));
  const [changeOpen, setChangeOpen] = useState<boolean>(requestedPlan !== null);
  const [savedCard, setSavedCard] = useState<SavedCardInfo | null>(null);
  const [profile, setProfile] = useState<BillingProfile | null>(null);
  const [paymentOrderId, setPaymentOrderId] = useState<number | null>(null);
  const [historyKey, setHistoryKey] = useState(0);
  const [canceling, setCanceling] = useState(false);
  const [keeping, setKeeping] = useState(false);

  useEffect(() => {
    const site = import.meta.env.VITE_WEBSITE_NAME || 'Viralt';
    document.title = `${t('billing.title')} | ${site}`;
  }, [t]);

  useEffect(() => {
    void loadPlans();
    void loadSubscription();
  }, [loadPlans, loadSubscription]);

  useEffect(() => {
    let active = true;
    getSavedCard().then((result) => { if (active) setSavedCard(result.card); }).catch((): void => undefined);
    getProfile().then((result) => { if (active) setProfile(result.profile); }).catch((): void => undefined);
    return () => { active = false; };
  }, [getSavedCard, getProfile]);

  const refresh = useCallback(() => {
    void loadSubscription();
    setHistoryKey((key) => key + 1);
  }, [loadSubscription]);

  const closeChange = () => {
    setChangeOpen(false);
    if (searchParams.has('change')) {
      const next = new URLSearchParams(searchParams);
      next.delete('change');
      setSearchParams(next, { replace: true });
    }
  };

  const cancel = async () => {
    if (!subscription) return;
    const name = planName(t, subscription.planKey);
    const ok = await confirm({
      title: t('billing.account.cancelTitle'),
      description: t('billing.account.cancelBody', { plan: name, date: formatBillingDate(subscription.planRenewsAt, i18n.language) }),
      confirmLabel: t('billing.account.cancelConfirm'),
      cancelLabel: t('billing.account.cancelKeep'),
      tone: 'danger',
    });
    if (!ok) return;
    setCanceling(true);
    try {
      const result = await cancelSubscription();
      if (!result.sucesso) throw new Error(result.mensagem ?? t('billing.errors.genericText'));
      toast.success(t('billing.account.canceled'));
      refresh();
    } catch (err) {
      toast.error(toBillingError(t, err).message);
    } finally {
      setCanceling(false);
    }
  };

  /** "Manter assinatura" / "Desfazer": `PUT api/Billing/plan` with the current plan. */
  const keep = async () => {
    if (!subscription) return;
    setKeeping(true);
    try {
      const result = await changePlan(subscription.planKey);
      if (!result.sucesso) throw new Error(result.mensagem ?? t('billing.errors.genericText'));
      toast.success(t('billing.account.kept'));
      refresh();
    } catch (err) {
      toast.error(toBillingError(t, err).message);
    } finally {
      setKeeping(false);
    }
  };

  const onPaymentFinal = (payment: PaymentCheckout) => {
    if (payment.status === 'paid') toast.success(t('billing.checkout.successTitle'));
    refresh();
  };

  const loadingSubscription = !subscription && (subscriptionState === 'idle' || subscriptionState === 'loading');

  return (
    <PageContainer className="max-w-5xl">
      <PageHeader title={t('billing.title')} description={t('billing.subtitle')} />

      {subscriptionState === 'failed' && !subscription && (
        <Alert
          variant="danger"
          title={t('billing.account.loadFailed')}
          action={<Button variant="outline" size="sm" onClick={() => { void loadSubscription(); }}>{t('billing.tryAgain')}</Button>}
        />
      )}

      {loadingSubscription && (
        <div className="flex flex-col gap-6" aria-busy="true">
          <SkeletonCard />
          <SkeletonCard />
        </div>
      )}

      {subscription && (
        <div className="flex flex-col gap-6">
          <StatusAlert subscription={subscription} busy={keeping} onPay={setPaymentOrderId} onKeep={() => { void keep(); }} />

          <PlanSummaryCard
            subscription={subscription}
            price={priceOf(plans, subscription.planKey)}
            onChangePlan={() => setChangeOpen(true)}
            onCancel={() => { void cancel(); }}
            canceling={canceling}
          />

          {changeOpen && (
            <ChangePlanSection
              plans={plans}
              subscription={subscription}
              paymentsEnabled={payments.enabled}
              initialPlan={requestedPlan}
              onClose={closeChange}
              onChanged={refresh}
            />
          )}

          <BillingDetailsCard
            subscription={subscription}
            savedCard={savedCard}
            profile={profile}
            paymentsEnabled={payments.enabled}
            onSavedCardChange={setSavedCard}
            onProfileChange={setProfile}
            onSubscriptionCardChange={refresh}
          />

          <OrderHistory onViewPayment={setPaymentOrderId} reloadKey={historyKey} />
        </div>
      )}

      <PaymentModal orderId={paymentOrderId} onClose={() => setPaymentOrderId(null)} onFinal={onPaymentFinal} />
    </PageContainer>
  );
};

export default AccountPlanPage;
