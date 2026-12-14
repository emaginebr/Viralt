import { useCallback, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, Navigate, useNavigate, useSearchParams } from 'react-router-dom';
import { toast } from 'sonner';
import { PLAN_KEYS, type BillingProfile, type PlanKey, type SavedCardInfo, type SubscriptionInfo } from '../../types/billing';
import { useBilling } from '../../hooks/useBilling';
import { Alert, Button, PageContainer, PageHeader, Skeleton, SkeletonGroup, buttonClasses } from '../../Components/ui';
import { planName, priceOf } from '../../Components/billing/planFormat';
import { formatBillingDate, isRenewalDue } from '../../Components/billing/billingFormat';
import { toBillingError } from '../../Components/billing/billingErrors';
import { PlanHeroCard, PLAN_CHANGE_URL } from './PlanHeroCard';
import { NextChargeCard, UpgradeCard } from './NextChargeCard';
import { UsageCard } from './UsageCard';
import { PaymentMethodCard } from './PaymentMethodCard';
import { OrderHistory, orderPaymentUrl } from './OrderHistory';
import { CancelSubscriptionSection } from './CancelSubscriptionSection';
import { isOverdue } from './planPageUtils';

const toPlanKey = (value: string | null): PlanKey | null =>
  (value && (PLAN_KEYS as readonly string[]).includes(value) ? (value as PlanKey) : null);

/** `/account/plan/change` with an optional preselected plan. */
const planChangeUrl = (plan: PlanKey | null): string => (plan ? `${PLAN_CHANGE_URL}?plan=${plan}` : PLAN_CHANGE_URL);

/**
 * Status alert (docs/design/account-plan.md §4.1): only overdue and pending payment. Canceled and
 * scheduled changes live in the timeline of the plan card. "Pagar agora" / "Ver pagamento" open the
 * `payment` step of the wizard (`/account/plan/checkout?order=`), never a modal (feature 018).
 */
const StatusAlert = ({ subscription }: { subscription: SubscriptionInfo }) => {
  const { t, i18n } = useTranslation();
  const name = planName(t, subscription.planKey);
  const until = formatBillingDate(subscription.planRenewsAt, i18n.language);
  const orderId = subscription.pendingOrderId;

  if (isOverdue(subscription)) {
    return (
      <div className="lg:col-span-12">
        <Alert
          variant="danger"
          title={t('billing.account.alerts.overdueTitle')}
          action={orderId !== null ? (
            <Link to={orderPaymentUrl(orderId)} className={buttonClasses({ variant: 'primary', size: 'sm' })}>
              {t('billing.account.alerts.payNow')}
            </Link>
          ) : undefined}
        >
          {t('billing.account.alerts.overdueText', { plan: name, date: formatBillingDate(subscription.nextDueDate, i18n.language) || until })}
        </Alert>
      </div>
    );
  }
  if (orderId !== null && isRenewalDue(subscription)) {
    // Renewal inside the notice window (feature 019): a reminder with the payment link, not a problem.
    const due = formatBillingDate(subscription.nextDueDate, i18n.language);
    return (
      <div className="lg:col-span-12">
        <Alert
          variant="info"
          title={due ? t('billing.account.alerts.renewalDueTitle', { date: due }) : t('billing.account.alerts.renewalDueTitleNoDate')}
          action={(
            <Link to={orderPaymentUrl(orderId)} className={buttonClasses({ variant: 'primary', size: 'sm' })}>
              {t('billing.account.alerts.payNow')}
            </Link>
          )}
        >
          {t('billing.account.alerts.renewalDueText', { plan: name })}
        </Alert>
      </div>
    );
  }
  if (orderId !== null) {
    return (
      <div className="lg:col-span-12">
        <Alert
          variant="info"
          title={t('billing.account.alerts.pendingTitle')}
          action={(
            <Link to={orderPaymentUrl(orderId)} className={buttonClasses({ variant: 'outline', size: 'sm' })}>
              {t('billing.history.viewPayment')}
            </Link>
          )}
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
 * method and payer, history and, isolated at the end, the cancellation. Feature 018: every action
 * is a link to its own page or wizard step — no modal and no confirm dialog.
 */
const AccountPlanPage = () => {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const {
    plans, payments, subscription, subscriptionState, loadPlans, loadSubscription,
    getSavedCard, getProfile, changePlan,
  } = useBilling();
  const [savedCard, setSavedCard] = useState<SavedCardInfo | null>(null);
  const [profile, setProfile] = useState<BillingProfile | null>(null);
  const [historyKey, setHistoryKey] = useState(0);
  const [keeping, setKeeping] = useState(false);

  // Legacy links (`?change=x` / `?plan=x`) now open the plan change page.
  const legacyPlan = searchParams.has('change') || searchParams.has('plan')
    ? toPlanKey(searchParams.get('change') ?? searchParams.get('plan'))
    : undefined;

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

  /** "Manter assinatura" / "Desfazer troca": `PUT api/Billing/plan` with the current plan (reversible). */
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

  if (legacyPlan !== undefined) return <Navigate to={planChangeUrl(legacyPlan)} replace />;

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
          <StatusAlert subscription={subscription} />

          <PlanHeroCard
            subscription={subscription}
            price={priceOf(plans, subscription.planKey)}
            keeping={keeping}
            onKeep={() => { void keep(); }}
          />

          {isFree ? (
            <UpgradeCard subscription={subscription} plans={plans} paymentsEnabled={payments.enabled} />
          ) : (
            <NextChargeCard subscription={subscription} paymentsEnabled={payments.enabled} />
          )}

          <UsageCard subscription={subscription} plans={plans} onOpenPlans={(plan) => navigate(planChangeUrl(plan))} />

          <PaymentMethodCard
            subscription={subscription}
            savedCard={savedCard}
            profile={profile}
            paymentsEnabled={payments.enabled}
            onSavedCardChange={setSavedCard}
          />

          <OrderHistory reloadKey={historyKey} />

          {canCancel && <CancelSubscriptionSection planName={planName(t, subscription.planKey)} />}
        </div>
      )}
    </PageContainer>
  );
};

export default AccountPlanPage;
