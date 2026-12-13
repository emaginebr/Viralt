import { useCallback, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router-dom';
import { toast } from 'sonner';
import { PLAN_KEYS, type BillingProfile, type PaymentCheckout, type PlanKey, type SavedCardInfo, type SubscriptionInfo } from '../../types/billing';
import { useBilling } from '../../hooks/useBilling';
import { Alert, Button, PageContainer, PageHeader, Skeleton, SkeletonGroup, useConfirm } from '../../Components/ui';
import { planName, priceOf } from '../../Components/billing/planFormat';
import { formatBillingDate } from '../../Components/billing/billingFormat';
import { toBillingError } from '../../Components/billing/billingErrors';
import { PlanHeroCard } from './PlanHeroCard';
import { NextChargeCard, UpgradeCard } from './NextChargeCard';
import { UsageCard } from './UsageCard';
import { PaymentMethodCard } from './PaymentMethodCard';
import { ChangeCardModal } from './ChangeCardModal';
import { ChangePlanModal } from './ChangePlanModal';
import { OrderHistory } from './OrderHistory';
import { CancelSubscriptionSection } from './CancelSubscriptionSection';
import { PaymentModal } from './PaymentModal';
import { isOverdue } from './planPageUtils';

const toPlanKey = (value: string | null): PlanKey | null =>
  (value && (PLAN_KEYS as readonly string[]).includes(value) ? (value as PlanKey) : null);

/**
 * Status alert (docs/design/account-plan.md §4.1): only overdue and pending payment. Canceled and
 * scheduled changes live in the timeline of the plan card.
 */
const StatusAlert = ({ subscription, onPay }: { subscription: SubscriptionInfo; onPay: (orderId: number) => void }) => {
  const { t, i18n } = useTranslation();
  const name = planName(t, subscription.planKey);
  const until = formatBillingDate(subscription.planRenewsAt, i18n.language);

  if (isOverdue(subscription)) {
    return (
      <div className="lg:col-span-12">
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
      </div>
    );
  }
  if (subscription.pendingOrderId !== null) {
    return (
      <div className="lg:col-span-12">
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
      </div>
    );
  }
  return null;
};

/** Loading state with the same grid as the final layout (§3): 7/5, 7/5, 12. */
const PageSkeleton = ({ label }: { label: string }) => (
  <SkeletonGroup label={label} className="grid gap-4 md:gap-6 lg:grid-cols-12">
    <Skeleton className="h-72 rounded-lg lg:col-span-7" />
    <Skeleton className="h-72 rounded-lg lg:col-span-5" />
    <Skeleton className="h-48 rounded-lg lg:col-span-7" />
    <Skeleton className="h-48 rounded-lg lg:col-span-5" />
    <Skeleton className="h-64 rounded-lg lg:col-span-12" />
  </SkeletonGroup>
);

/**
 * `/account/plan` — "Plano e pagamentos" (feature 017, docs/design/account-plan.md, direction
 * "Extrato de assinatura"): plan with timeline, next charge (or upgrade on Free), usage, payment
 * method and payer, history and, isolated at the end, the cancellation.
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
  const [changeInitial, setChangeInitial] = useState<PlanKey | null>(requestedPlan);
  const [cardModal, setCardModal] = useState(false);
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

  const openChange = (plan: PlanKey | null = null) => {
    setChangeInitial(plan);
    setChangeOpen(true);
  };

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

  /** "Manter assinatura" / "Desfazer troca": `PUT api/Billing/plan` with the current plan. */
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
  const isFree = subscription?.planKey === 'free';
  const canCancel = !!subscription && !isFree && !subscription.cancelAtPeriodEnd;

  return (
    <PageContainer className="max-w-6xl">
      <PageHeader title={t('billing.title')} description={t('billing.subtitle')} />

      {subscriptionState === 'failed' && !subscription && (
        <Alert
          variant="danger"
          title={t('billing.account.loadFailed')}
          action={<Button variant="outline" size="sm" onClick={() => { void loadSubscription(); }}>{t('billing.tryAgain')}</Button>}
        />
      )}

      {loadingSubscription && <PageSkeleton label={t('plans.loading')} />}

      {subscription && (
        <div className="grid gap-4 md:gap-6 lg:grid-cols-12">
          <StatusAlert subscription={subscription} onPay={setPaymentOrderId} />

          <PlanHeroCard
            subscription={subscription}
            price={priceOf(plans, subscription.planKey)}
            keeping={keeping}
            onChangePlan={() => openChange()}
            onKeep={() => { void keep(); }}
          />

          {isFree ? (
            <UpgradeCard subscription={subscription} plans={plans} paymentsEnabled={payments.enabled} />
          ) : (
            <NextChargeCard
              subscription={subscription}
              paymentsEnabled={payments.enabled}
              onChangeCard={() => setCardModal(true)}
            />
          )}

          <UsageCard subscription={subscription} plans={plans} onOpenPlans={openChange} />

          <PaymentMethodCard
            subscription={subscription}
            savedCard={savedCard}
            profile={profile}
            paymentsEnabled={payments.enabled}
            onSavedCardChange={setSavedCard}
            onProfileChange={setProfile}
            onChangeCard={() => setCardModal(true)}
          />

          <OrderHistory onViewPayment={setPaymentOrderId} reloadKey={historyKey} />

          {canCancel && (
            <CancelSubscriptionSection
              planName={planName(t, subscription.planKey)}
              onCancel={() => { void cancel(); }}
              canceling={canceling}
            />
          )}
        </div>
      )}

      {subscription && (
        <ChangePlanModal
          open={changeOpen}
          plans={plans}
          subscription={subscription}
          paymentsEnabled={payments.enabled}
          initialPlan={changeInitial}
          onClose={closeChange}
          onChanged={refresh}
        />
      )}

      <ChangeCardModal
        open={cardModal}
        onOpenChange={setCardModal}
        savedCard={savedCard}
        profile={profile}
        onSavedCardChange={setSavedCard}
        onSubscriptionCardChange={refresh}
      />

      <PaymentModal orderId={paymentOrderId} onClose={() => setPaymentOrderId(null)} onFinal={onPaymentFinal} />
    </PageContainer>
  );
};

export default AccountPlanPage;
