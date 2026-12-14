import { useEffect, useRef, useState } from 'react';
import { Link, Navigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faArrowLeft } from '@fortawesome/free-solid-svg-icons';
import type { BillingProfile, PaymentCheckout } from '../../types/billing';
import { useBilling } from '../../hooks/useBilling';
import { useAuth } from '../../hooks/useAuth';
import { Alert, Button, PageContainer, PageHeader, SkeletonCard } from '../../Components/ui';
import Breadcrumb from '../../Components/Breadcrumb';
import { ACCOUNT_PLAN_URL } from '../../Components/billing/OrderPaymentView';
import { planName } from '../../Components/billing/planFormat';
import { cardLabel } from '../../Components/billing/billingFormat';
import { toBillingError, type BillingErrorView } from '../../Components/billing/billingErrors';
import { CheckoutStepper } from './CheckoutStepper';
import { OrderSummary } from './OrderSummary';
import { useCheckoutWizard } from './useCheckoutWizard';
import { stepIndex, type WizardMethod } from './wizardState';
import { PlanStep } from './steps/PlanStep';
import { PayerStep } from './steps/PayerStep';
import { MethodStep } from './steps/MethodStep';
import { PaymentStep } from './steps/PaymentStep';
import { DoneStep } from './steps/DoneStep';

/**
 * Checkout wizard `/account/plan/checkout?plan=&step=&method=&order=` (feature 018,
 * docs/design/payment-wizard.md, contracts/ui-routes.md): Plano → Pagador → Forma → Pagamento →
 * Conclusão, state in the URL (push to move forward, replace to correct), no modal anywhere.
 * PIX/boleto are created only by "Gerar" at the payment step; card data stays in `CreditCardForm`.
 */
const CheckoutPage = () => {
  const { t } = useTranslation();
  const { user } = useAuth();
  const { subscription, currentPlanKey, loadSubscription, updateProfile } = useBilling();
  const wizard = useCheckoutWizard();
  const { params, plan, planKey, preview, profile, savedCard, order, loadState, resolution } = wizard;
  const step = params.step ?? 'plan';

  const [payerSaving, setPayerSaving] = useState(false);
  const [payerError, setPayerError] = useState<BillingErrorView | null>(null);
  const [payerNotice, setPayerNotice] = useState<BillingErrorView | null>(null);
  /** CPF/CNPJ typed in this session (the API only returns it masked); memory only. */
  const [payerDocument, setPayerDocument] = useState<string | null>(null);
  const headingRef = useRef<HTMLHeadingElement>(null);
  const firstFocus = useRef(true);

  const name = planName(t, planKey, plan?.name);

  useEffect(() => {
    const site = import.meta.env.VITE_WEBSITE_NAME || 'Viralt';
    document.title = `${t('billing.wizard.title.checkout', { plan: name })} · ${site}`;
  }, [t, name]);

  // Focus the step title on every step change (not on the first render).
  useEffect(() => {
    if (loadState !== 'ready') return;
    if (firstFocus.current) { firstFocus.current = false; return; }
    headingRef.current?.focus();
  }, [step, loadState]);

  if (resolution?.kind === 'redirect') return <Navigate to={resolution.to} replace />;

  const savePayer = async (next: BillingProfile): Promise<boolean> => {
    setPayerSaving(true);
    setPayerError(null);
    try {
      const result = await updateProfile(next);
      wizard.setProfile(result.profile ?? { name: next.name, cpfCnpj: next.cpfCnpj });
      setPayerDocument(next.cpfCnpj);
      setPayerNotice(null);
      // Changing the document removes the saved card (contracts/api-billing.md).
      void wizard.refreshSavedCard();
      wizard.go('method');
      return true;
    } catch (err) {
      setPayerError(toBillingError(t, err));
      return false;
    } finally {
      setPayerSaving(false);
    }
  };

  const onCreated = (created: PaymentCheckout): void => {
    wizard.setOrder(created);
    wizard.replace({ step: 'payment', order: created.orderId, method: params.method ?? created.method });
  };

  const onPaid = (paid: PaymentCheckout): void => {
    wizard.setOrder(paid);
    void loadSubscription();
    toast.success(t('billing.wizard.done.title'));
    if (params.order === paid.orderId) wizard.replace({ step: 'done', order: paid.orderId });
    else wizard.go('done', { order: paid.orderId });
  };

  const backToMethod = (): void => {
    if (params.order !== null) {
      wizard.setOrder(null);
      wizard.replace({ step: 'method', order: null });
    } else {
      wizard.go('method');
    }
  };

  const errorAlert = (view: BillingErrorView | null) => view && (
    <Alert variant={view.kind === 'profileRequired' ? 'warning' : 'danger'} title={view.title}>
      <p>{view.message}</p>
      {view.details.length > 0 && <ul className="mt-1 list-disc pl-5">{view.details.map((d) => <li key={d}>{d}</li>)}</ul>}
    </Alert>
  );

  const methodLabel = (method: WizardMethod | null): string | null => {
    if (!method || stepIndex(step) < stepIndex('payment')) return null;
    if (method === 'saved_card' && savedCard) return cardLabel(t, savedCard);
    if (method === 'saved_card' || method === 'credit_card') return t('billing.wizard.method.card');
    return t(`billing.wizard.method.${method}`);
  };

  const ready = loadState === 'ready' && resolution?.kind === 'step';
  const charged = order !== null && params.order === order.orderId;

  return (
    <PageContainer variant="wide" className="py-6 lg:py-8">
      <PageHeader
        title={t('billing.wizard.title.checkout', { plan: name })}
        breadcrumb={(
          <Breadcrumb
            className="mb-1"
            items={[
              { label: t('billing.wizard.breadcrumb.panel'), to: '/admin' },
              { label: t('billing.wizard.breadcrumb.plan'), to: ACCOUNT_PLAN_URL },
              { label: t('billing.wizard.title.checkout', { plan: name }) },
            ]}
          />
        )}
        actions={(
          <Button asChild variant="ghost" size="sm" leftIcon={<FontAwesomeIcon icon={faArrowLeft} aria-hidden="true" />}>
            <Link to={ACCOUNT_PLAN_URL}>{t('billing.wizard.back.plan')}</Link>
          </Button>
        )}
      />

      {loadState === 'failed' ? (
        <Alert
          variant="danger"
          title={t('billing.checkout.loadFailedTitle')}
          action={<Button variant="outline" size="sm" onClick={wizard.reload}>{t('billing.tryAgain')}</Button>}
        >
          {t('billing.checkout.loadFailedText')}
        </Alert>
      ) : (
        <div className="flex flex-col gap-6" data-testid="checkout-page-wizard">
          <CheckoutStepper current={step} />
          <div className="grid gap-6 lg:grid-cols-[minmax(0,1fr)_22rem]">
            {plan && step !== 'done' && (
              <div className="lg:col-start-2 lg:row-start-1">
                <OrderSummary
                  plan={plan}
                  preview={preview}
                  loading={!ready}
                  methodLabel={methodLabel(params.method)}
                  payerName={stepIndex(step) >= stepIndex('method') ? profile?.name ?? null : null}
                  onEditPayer={!charged && stepIndex(step) >= stepIndex('method') ? () => wizard.go('payer') : undefined}
                />
              </div>
            )}

            <div aria-live="polite" className="flex min-w-0 flex-col gap-5 lg:col-start-1 lg:row-start-1">
              {!ready && <SkeletonCard />}

              {ready && plan && step === 'plan' && (
                <PlanStep ref={headingRef} plan={plan} preview={preview} currentPlanKey={currentPlanKey} onNext={() => wizard.go('payer')} />
              )}

              {ready && step === 'payer' && (
                <PayerStep
                  ref={headingRef}
                  profile={profile}
                  defaultName={user?.name ?? ''}
                  hasSavedCard={Boolean(savedCard)}
                  saving={payerSaving}
                  error={errorAlert(payerError)}
                  notice={errorAlert(payerNotice)}
                  onSave={savePayer}
                  onBack={() => wizard.go('plan')}
                  onNext={() => wizard.go('method')}
                />
              )}

              {ready && step === 'method' && (
                <MethodStep
                  ref={headingRef}
                  methods={wizard.methods}
                  savedCard={savedCard}
                  paymentsEnabled={wizard.paymentsEnabled}
                  initial={params.method}
                  onBack={() => wizard.go('payer')}
                  onNext={(method) => wizard.go('payment', { method })}
                />
              )}

              {ready && planKey && step === 'payment' && params.method && (
                <PaymentStep
                  ref={headingRef}
                  planKey={planKey}
                  method={params.method}
                  amount={preview?.totalAmount ?? plan?.price ?? 0}
                  order={charged ? order : null}
                  savedCard={savedCard}
                  profile={profile}
                  payerDocument={payerDocument}
                  paymentsEnabled={wizard.paymentsEnabled}
                  onCreated={onCreated}
                  onPaid={onPaid}
                  onSwitchMethod={backToMethod}
                  onUseNewCard={() => wizard.replace({ method: 'credit_card' })}
                  onSavedCardGone={() => { void wizard.refreshSavedCard(); wizard.replace({ method: 'credit_card' }); }}
                  onProfileRequired={(view) => { setPayerNotice(view); wizard.go('payer'); }}
                />
              )}

              {ready && plan && step === 'done' && (
                <DoneStep ref={headingRef} plan={plan} order={charged ? order : null} subscription={subscription} />
              )}
            </div>
          </div>
        </div>
      )}
    </PageContainer>
  );
};

export default CheckoutPage;
