import { useCallback, useEffect, useRef, useState } from 'react';
import { Link, Navigate, useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faCircleCheck } from '@fortawesome/free-solid-svg-icons';
import {
  PLAN_KEYS,
  type BillingProfile,
  type PaymentCheckout,
  type PaymentMethod,
  type PlanKey,
  type PlanPreviewInfo,
  type SavedCardInfo,
} from '../../types/billing';
import { useBilling } from '../../hooks/useBilling';
import { Alert, Button, Card, PageContainer, PageHeader, SkeletonCard } from '../../Components/ui';
import Breadcrumb from '../../Components/Breadcrumb';
import { PayerForm } from '../../Components/billing/PayerForm';
import { PlanFeatureList } from '../../Components/billing/PlanFeatureList';
import { OrderPaymentView, ACCOUNT_PLAN_URL } from '../../Components/billing/OrderPaymentView';
import { formatBrl, planName } from '../../Components/billing/planFormat';
import { toBillingError, type BillingErrorView } from '../../Components/billing/billingErrors';
import { CheckoutStepper, type CheckoutStep } from './CheckoutStepper';
import { OrderSummary } from './OrderSummary';
import { PaymentStep } from './PaymentStep';

const toPlanKey = (value: string | null): PlanKey | null =>
  (value && (PLAN_KEYS as readonly string[]).includes(value) ? (value as PlanKey) : null);

type LoadState = 'loading' | 'ready' | 'failed';

/**
 * Checkout `/account/plan/checkout?plan={key}` (T023, docs/design/pricing.md §4): payer data, payment
 * by saved card / card / PIX / boleto on this page (no redirect, no frame), polling until the
 * payment is confirmed. Card data lives only in the local state of the card form.
 */
const CheckoutPage = () => {
  const { t } = useTranslation();
  const [searchParams] = useSearchParams();
  const planKey = toPlanKey(searchParams.get('plan'));
  const {
    plans, payments, loadPlans, subscription, subscriptionState, currentPlanKey, loadSubscription,
    previewPlan, getProfile, updateProfile, getSavedCard, cancelOrder, getOrderPayment,
  } = useBilling();

  const [loadState, setLoadState] = useState<LoadState>('loading');
  const [preview, setPreview] = useState<PlanPreviewInfo | null>(null);
  const [profile, setProfile] = useState<BillingProfile | null>(null);
  const [payerDocument, setPayerDocument] = useState<string | null>(null);
  const [savedCard, setSavedCard] = useState<SavedCardInfo | null>(null);
  const [step, setStep] = useState<CheckoutStep>('payer');
  const [editingPayer, setEditingPayer] = useState(false);
  const [payerSaving, setPayerSaving] = useState(false);
  const [payerError, setPayerError] = useState<BillingErrorView | null>(null);
  const [payment, setPayment] = useState<PaymentCheckout | null>(null);
  const [paid, setPaid] = useState(false);
  const [canceling, setCanceling] = useState(false);
  const [retryMethod, setRetryMethod] = useState<PaymentMethod | null>(null);
  const [notDowngrade, setNotDowngrade] = useState(true);
  /** Why an existing pending payment is shown instead of a new one (409 payment/subscription pending). */
  const [pendingNotice, setPendingNotice] = useState<BillingErrorView | null>(null);
  const headingRef = useRef<HTMLHeadingElement>(null);
  const firstStep = useRef(true);

  const plan = planKey ? plans.find((item) => item.key === planKey) ?? null : null;
  const name = planName(t, planKey, plan?.name);

  useEffect(() => { void loadPlans(); }, [loadPlans]);

  useEffect(() => {
    const site = import.meta.env.VITE_WEBSITE_NAME || 'Viralt';
    document.title = `${t('billing.checkout.pageTitle', { plan: name })} | ${site}`;
  }, [t, name]);

  const refreshSavedCard = useCallback(async (): Promise<void> => {
    try {
      const result = await getSavedCard();
      setSavedCard(result.card);
    } catch {
      setSavedCard(null);
    }
  }, [getSavedCard]);

  const load = useCallback(async (): Promise<void> => {
    if (!planKey || planKey === 'free') return;
    setLoadState('loading');
    try {
      const [previewResult, profileResult] = await Promise.all([previewPlan(planKey), getProfile()]);
      const nextPreview = previewResult.preview;
      setPreview(nextPreview);
      setNotDowngrade(!nextPreview || nextPreview.changeKind === 'upgrade');
      setProfile(profileResult.profile);
      setStep(profileResult.profile ? 'payment' : 'payer');
      await refreshSavedCard();
      setLoadState('ready');
    } catch {
      setLoadState('failed');
    }
  }, [planKey, previewPlan, getProfile, refreshSavedCard]);

  useEffect(() => { void load(); }, [load]);

  // Focus the heading of the step on every change (not on the first render).
  useEffect(() => {
    if (firstStep.current) { firstStep.current = false; return; }
    headingRef.current?.focus();
  }, [step, paid]);

  // Invalid plan, Free, the current plan or a downgrade → "Plano e pagamentos".
  if (!planKey || planKey === 'free') return <Navigate to={ACCOUNT_PLAN_URL} replace />;
  const isCurrent = subscriptionState === 'ready' && currentPlanKey === planKey && subscription?.status !== 'pending' && !paid && !payment;
  if (isCurrent) return <Navigate to={ACCOUNT_PLAN_URL} replace />;
  if (!notDowngrade) return <Navigate to={`${ACCOUNT_PLAN_URL}?change=${planKey}`} replace />;

  const savePayer = async (next: BillingProfile): Promise<void> => {
    setPayerSaving(true);
    setPayerError(null);
    try {
      const result = await updateProfile(next);
      setProfile(result.profile ?? { name: next.name, cpfCnpj: next.cpfCnpj });
      setPayerDocument(next.cpfCnpj);
      setEditingPayer(false);
      setStep('payment');
      // Changing the document removes the saved card (contracts/api-billing.md).
      void refreshSavedCard();
    } catch (err) {
      const view = toBillingError(t, err);
      if (view.kind === 'session') toast.error(view.message);
      else setPayerError(view);
    } finally {
      setPayerSaving(false);
    }
  };

  const handleResult = (result: PaymentCheckout): void => {
    setRetryMethod(null);
    setPendingNotice(null);
    setPayment(result);
    setStep('confirm');
    if (result.status === 'paid') {
      setPaid(true);
      void loadSubscription();
    }
  };

  /**
   * 400 `billing_profile_required` (first PIX/boleto without CPF/CNPJ): back to the payer data with
   * the reason; after saving, the same method is preselected.
   */
  const handleProfileRequired = (view: BillingErrorView, method: PaymentMethod | null): void => {
    setRetryMethod(method);
    setEditingPayer(false);
    setPayerError(view);
    setStep('payer');
  };

  /**
   * 409 `payment_pending` / `subscription_pending`: show the order already waiting for payment
   * (`GET api/Billing/orders/{id}/payment`) instead of an error. Returns false when it cannot be loaded.
   */
  const showPendingOrder = async (view: BillingErrorView): Promise<boolean> => {
    try {
      const pending = view.payment ?? (view.pendingOrderId ? (await getOrderPayment(view.pendingOrderId)).payment : null);
      if (!pending) return false;
      handleResult(pending);
      setPendingNotice(view);
      return true;
    } catch {
      return false;
    }
  };

  const handleFinal = (result: PaymentCheckout): void => {
    setPayment(result);
    if (result.status === 'paid') {
      setPaid(true);
      void loadSubscription();
    }
  };

  const cancelPending = async (): Promise<void> => {
    if (!payment) return;
    setCanceling(true);
    try {
      await cancelOrder(payment.orderId);
      toast.success(t('billing.checkout.paymentCanceled'));
      setPendingNotice(null);
      setPayment(null);
      setStep('payment');
    } catch (err) {
      toast.error(toBillingError(t, err).message);
    } finally {
      setCanceling(false);
    }
  };

  const regenerate = (): void => {
    setRetryMethod(payment?.method ?? null);
    setPendingNotice(null);
    setPayment(null);
    setStep('payment');
  };

  const amount = preview?.totalAmount ?? plan?.price ?? 0;
  const methods = payments.methods.length > 0 ? payments.methods : (['pix', 'boleto', 'credit_card'] as PaymentMethod[]);
  const errorAlert = (view: BillingErrorView | null) => view && (
    <Alert variant={view.kind === 'profileRequired' ? 'warning' : 'danger'} title={view.title}>
      <p>{view.message}</p>
      {view.details.length > 0 && <ul className="mt-1 list-disc pl-5">{view.details.map((d) => <li key={d}>{d}</li>)}</ul>}
    </Alert>
  );

  const stepTitle = paid ? t('billing.success.title') : t(`billing.checkout.steps.${step}`);

  return (
    <PageContainer className="max-w-5xl">
      <PageHeader
        title={t('billing.checkout.title', { plan: name })}
        breadcrumb={
          <Breadcrumb
            className="mb-1"
            items={[{ label: t('billing.title'), to: ACCOUNT_PLAN_URL }, { label: t('billing.checkout.breadcrumb') }]}
          />
        }
      />

      {loadState === 'failed' ? (
        <Alert
          variant="danger"
          title={t('billing.checkout.loadFailedTitle')}
          action={<Button variant="outline" size="sm" onClick={() => { void load(); }}>{t('billing.tryAgain')}</Button>}
        >
          {t('billing.checkout.loadFailedText')}
        </Alert>
      ) : (
        <div className="grid gap-6 lg:grid-cols-[minmax(0,1fr)_22rem]">
          {plan && (
            <div className="lg:col-start-2 lg:row-start-1">
              <OrderSummary plan={plan} preview={preview} loading={loadState === 'loading'} />
            </div>
          )}

          <section aria-labelledby="checkout-step-title" className="flex min-w-0 flex-col gap-5 lg:col-start-1 lg:row-start-1">
            <CheckoutStepper current={paid ? 'confirm' : step} />
            <h2 id="checkout-step-title" ref={headingRef} tabIndex={-1} className="font-display text-2xl font-bold outline-none">
              {stepTitle}
            </h2>

            {loadState === 'loading' && <SkeletonCard />}

            {loadState === 'ready' && step === 'payer' && (
              <Card className="p-5">
                <p className="mb-4 text-sm text-muted-foreground">{t('billing.payer.intro')}</p>
                <PayerForm
                  initialName={profile?.name ?? ''}
                  submitLabel={t('billing.continue')}
                  submitting={payerSaving}
                  error={errorAlert(payerError)}
                  onSubmit={savePayer}
                  idPrefix="checkout-payer"
                />
              </Card>
            )}

            {loadState === 'ready' && step === 'payment' && (
              <>
                {profile && !editingPayer && (
                  <div className="flex flex-wrap items-center justify-between gap-2 rounded-lg bg-surface-2 px-4 py-3 text-sm">
                    <span>{t('billing.payer.summary', { name: profile.name, document: profile.cpfCnpj })}</span>
                    <Button variant="ghost" size="sm" onClick={() => setEditingPayer(true)}>{t('billing.payer.change')}</Button>
                  </div>
                )}
                {editingPayer && (
                  <Card className="p-5">
                    <PayerForm
                      initialName={profile?.name ?? ''}
                      submitLabel={t('billing.save')}
                      submitting={payerSaving}
                      error={errorAlert(payerError)}
                      notice={savedCard ? <Alert variant="warning">{t('billing.payer.removesCard')}</Alert> : undefined}
                      onSubmit={savePayer}
                      idPrefix="checkout-payer-edit"
                      secondaryAction={<Button variant="ghost" onClick={() => setEditingPayer(false)}>{t('shared.cancel')}</Button>}
                    />
                  </Card>
                )}
                {!editingPayer && planKey && (
                  <PaymentStep
                    planKey={planKey}
                    amount={amount}
                    methods={methods}
                    paymentsEnabled={payments.enabled}
                    savedCard={savedCard}
                    onSavedCardGone={() => { void refreshSavedCard(); }}
                    profile={profile}
                    payerDocument={payerDocument}
                    initialMethod={retryMethod}
                    onResult={handleResult}
                    onProfileRequired={handleProfileRequired}
                    onPendingOrder={showPendingOrder}
                  />
                )}
              </>
            )}

            {step === 'confirm' && payment && !paid && pendingNotice && (
              <Alert variant="info" title={pendingNotice.title} id="checkout-pending-notice">
                {pendingNotice.message}
              </Alert>
            )}

            {step === 'confirm' && payment && !paid && (
              <OrderPaymentView
                payment={payment}
                onFinal={handleFinal}
                hideSuccess
                onCancel={payment.method !== 'credit_card' ? () => { void cancelPending(); } : undefined}
                canceling={canceling}
                onRegenerate={regenerate}
              />
            )}

            {paid && plan && (
              <Card className="flex flex-col items-center gap-4 p-6 text-center" data-testid="checkout-success">
                <span className="flex size-16 items-center justify-center rounded-full bg-success-subtle">
                  <FontAwesomeIcon icon={faCircleCheck} aria-hidden="true" className="text-3xl text-success" />
                </span>
                <p role="status" className="font-display text-xl font-bold">{t('billing.success.text', { plan: name })}</p>
                {payment && <p className="text-sm text-muted-foreground tabular-nums">{t('billing.success.amount', { amount: formatBrl(payment.amount) })}</p>}
                {payment?.cardSaved === true && (
                  <p className="text-sm text-muted-foreground">{payment.cardSavedMessage ?? t('billing.card.saved')}</p>
                )}
                <PlanFeatureList limits={plan.limits} />
                <Button asChild variant="primary">
                  <Link to={ACCOUNT_PLAN_URL}>{t('billing.goToPlan')}</Link>
                </Button>
              </Card>
            )}
          </section>
        </div>
      )}
    </PageContainer>
  );
};

export default CheckoutPage;
