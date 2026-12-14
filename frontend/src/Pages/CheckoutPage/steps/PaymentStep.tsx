import { forwardRef, useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { toast } from 'sonner';
import type {
  BillingProfile,
  CardHolderInput,
  CreditCardInput,
  PaymentCheckout,
  PaymentRequest,
  PlanKey,
  SavedCardInfo,
} from '../../../types/billing';
import { useBilling } from '../../../hooks/useBilling';
import { useAuth } from '../../../hooks/useAuth';
import { Alert, Button } from '../../../Components/ui';
import { WizardActions, WizardPanel } from '../../../Components/billing/WizardPanel';
import { CreditCardForm } from '../../../Components/billing/CreditCardForm';
import { SavedCardOption } from '../../../Components/billing/SavedCardOption';
import { OrderPaymentView } from '../../../Components/billing/OrderPaymentView';
import { formatBrl } from '../../../Components/billing/planFormat';
import { cardLabel, formatBillingDate, isRenewalNotYetDue } from '../../../Components/billing/billingFormat';
import { toBillingError, type BillingErrorView } from '../../../Components/billing/billingErrors';
import { CANCEL_SUBSCRIPTION_URL } from '../../AccountPlanPage/CancelSubscriptionSection';
import type { WizardMethod } from '../wizardState';

export interface PaymentStepProps {
  planKey: PlanKey;
  method: WizardMethod;
  /** Total charged today (preview). */
  amount: number;
  /** The charge of `order={id}` (existing or just created); null before "Gerar"/"Pagar". */
  order: PaymentCheckout | null;
  savedCard: SavedCardInfo | null;
  profile: BillingProfile | null;
  /** Raw CPF/CNPJ typed in this session (payer step), to fill the card holder; memory only. */
  payerDocument: string | null;
  paymentsEnabled: boolean;
  /** A charge now exists (PIX/boleto pending, card under analysis): `order={id}` via replace. */
  onCreated: (order: PaymentCheckout) => void;
  /** The order was paid (synchronously or by polling): go to `done`. */
  onPaid: (order: PaymentCheckout) => void;
  /** Back to `method` (before the charge exists, or after it expired/was canceled). */
  onSwitchMethod: () => void;
  /** Use a new card instead of the saved one (replace the method in the URL). */
  onUseNewCard: () => void;
  onSavedCardGone: () => void;
  /** 400 `billing_profile_required`: back to the payer step with the reason. */
  onProfileRequired: (view: BillingErrorView) => void;
}

const methodName = (t: ReturnType<typeof useTranslation>['t'], method: WizardMethod, savedCard: SavedCardInfo | null): string => {
  if (method === 'saved_card' && savedCard) return cardLabel(t, savedCard);
  if (method === 'credit_card' || method === 'saved_card') return t('billing.wizard.method.card');
  return t(`billing.wizard.method.${method}`);
};

/**
 * Step 4 "Pagamento" (docs/design/payment-wizard.md §6.4, research R3). The charge is created only
 * here, by the user's click: "Pagar" (card) or "Gerar PIX/boleto". Card fields live only in
 * `CreditCardForm`. After the charge exists there is no "Voltar"/"Trocar forma"; a pending PIX/boleto
 * offers "Cancelar cobrança" with an inline confirmation (no modal).
 */
export const PaymentStep = forwardRef<HTMLHeadingElement, PaymentStepProps>(({
  planKey, method, amount, order, savedCard, profile, payerDocument, paymentsEnabled,
  onCreated, onPaid, onSwitchMethod, onUseNewCard, onSavedCardGone, onProfileRequired,
}, ref) => {
  const { t, i18n } = useTranslation();
  const { user } = useAuth();
  const { subscribe, cancelOrder, getOrderPayment } = useBilling();
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<BillingErrorView | null>(null);
  const [pendingNotice, setPendingNotice] = useState<BillingErrorView | null>(null);
  const [unavailable, setUnavailable] = useState(!paymentsEnabled);
  const [confirmingCancel, setConfirmingCancel] = useState(false);
  const [canceling, setCanceling] = useState(false);
  const errorRef = useRef<HTMLDivElement>(null);
  const cancelTitleRef = useRef<HTMLHeadingElement>(null);

  useEffect(() => { if (error) errorRef.current?.focus(); }, [error]);
  useEffect(() => { if (confirmingCancel) cancelTitleRef.current?.focus(); }, [confirmingCancel]);

  const amountLabel = formatBrl(amount);
  const disabled = unavailable || submitting;
  const name = methodName(t, method, savedCard);

  /** 409 `payment_pending` / `subscription_pending`: open the order already waiting instead of an error. */
  const showPendingOrder = async (view: BillingErrorView): Promise<boolean> => {
    try {
      const pending = view.payment ?? (view.pendingOrderId ? (await getOrderPayment(view.pendingOrderId)).payment : null);
      if (!pending) return false;
      setPendingNotice(view);
      if (pending.status === 'paid') onPaid(pending); else onCreated(pending);
      return true;
    } catch {
      return false;
    }
  };

  const pay = async (request: PaymentRequest): Promise<void> => {
    setSubmitting(true);
    setError(null);
    try {
      const result = await subscribe(planKey, request);
      if (!result.payment) throw new Error(result.mensagem ?? '');
      if (result.payment.status === 'refused') {
        setError({ kind: 'refused', title: t('billing.errors.refusedTitle'), message: result.payment.message ?? t('billing.errors.refusedText'), details: [] });
        return;
      }
      if (result.payment.cardSaved === false) toast.warning(result.payment.cardSavedMessage ?? t('billing.card.notSaved'));
      if (result.payment.status === 'paid') onPaid(result.payment); else onCreated(result.payment);
    } catch (err) {
      const view = toBillingError(t, err);
      switch (view.kind) {
        case 'savedCardUnavailable':
          onSavedCardGone();
          setError(view);
          break;
        case 'unavailable':
          setUnavailable(true);
          break;
        case 'profileRequired':
          onProfileRequired(view);
          break;
        case 'paymentPending':
        case 'subscriptionPending':
          if (!(await showPendingOrder(view))) setError(view);
          break;
        case 'session':
          toast.error(view.message);
          break;
        default:
          setError(view);
      }
    } finally {
      setSubmitting(false);
    }
  };

  const payWithCard = (creditCard: CreditCardInput, creditCardHolder: CardHolderInput, saveCard: boolean): Promise<void> =>
    pay({ method: 'credit_card', creditCard, creditCardHolder, saveCard });

  const cancelCharge = async (): Promise<void> => {
    if (!order) return;
    setCanceling(true);
    try {
      await cancelOrder(order.orderId);
      toast.success(t('billing.wizard.payment.cancelled'));
      setConfirmingCancel(false);
      onSwitchMethod();
    } catch (err) {
      toast.error(toBillingError(t, err).message);
    } finally {
      setCanceling(false);
    }
  };

  const errorAlert = error && (
    <div ref={errorRef} tabIndex={-1} className="outline-none">
      <Alert
        variant={error.kind === 'savedCardUnavailable' || error.kind === 'subscriptionPending' || error.kind === 'paymentPending'
          ? 'info'
          : error.kind === 'rateLimited' ? 'warning' : 'danger'}
        title={error.title}
      >
        <p>{error.message}</p>
        {error.details.length > 0 && (
          <ul className="mt-1 list-disc pl-5">
            {error.details.map((detail) => <li key={detail}>{detail}</li>)}
          </ul>
        )}
      </Alert>
    </div>
  );

  const hasCharge = order !== null;
  // Only what the server accepts to cancel (feature 019): a renewal is never canceled here, only the subscription.
  const canCancelCharge = hasCharge && order.canCancel && order.status === 'pending';
  const isPendingRenewal = hasCharge && order.kind === 'renewal' && order.status === 'pending';
  // A monthly charge before its due date: calm "vence em {data}" note instead of "Aguardando a confirmação…".
  const dueOn = hasCharge && isRenewalNotYetDue(order) ? formatBillingDate(order.dueDate, i18n.language) : null;

  return (
    <WizardPanel
      ref={ref}
      title={t('billing.wizard.payment.title')}
      data-testid="wizard-payment"
      footer={hasCharge ? undefined : <WizardActions back={onSwitchMethod} />}
    >
      <p className="flex flex-wrap items-center gap-x-3 gap-y-1 text-sm text-muted-foreground">
        <span className="tabular-nums">{t('billing.wizard.payment.context', { method: name, amount: amountLabel })}</span>
        {!hasCharge && (
          <button type="button" className="font-semibold text-primary underline-offset-2 hover:underline" onClick={onSwitchMethod}>
            {t('billing.wizard.payment.switch')}
          </button>
        )}
      </p>

      {unavailable && (
        <Alert variant="warning" title={t('billing.errors.unavailableTitle')}>
          {t('billing.wizard.method.unavailable')}
        </Alert>
      )}

      {!hasCharge && method !== 'credit_card' && errorAlert}

      {!hasCharge && method === 'saved_card' && savedCard && (
        <SavedCardOption
          card={savedCard}
          amountLabel={t('billing.wizard.payment.payWith', { amount: amountLabel, card: cardLabel(t, savedCard) })}
          submitting={submitting}
          disabled={disabled}
          onPay={() => { void pay({ method: 'credit_card', useSavedCard: true }); }}
          onUseAnother={onUseNewCard}
        />
      )}

      {!hasCharge && method === 'credit_card' && (
        <CreditCardForm
          submitLabel={t('billing.wizard.payment.pay', { amount: amountLabel })}
          showSaveOption
          replacesCard={savedCard}
          payer={{ name: profile?.name || user?.name || '', email: user?.email ?? '', cpfCnpj: payerDocument }}
          submitting={submitting}
          disabled={unavailable}
          error={errorAlert}
          onSubmit={payWithCard}
          idPrefix="checkout-card"
        />
      )}

      {!hasCharge && (method === 'pix' || method === 'boleto') && (
        <div className="flex flex-col gap-2">
          <p className="text-sm text-muted-foreground">{t(`billing.checkout.${method}Intro`)}</p>
          <Button
            variant="primary"
            size="lg"
            fullWidth
            disabled={disabled}
            loading={submitting}
            loadingText={t('billing.checkout.processing')}
            onClick={() => { void pay({ method }); }}
          >
            {method === 'pix' ? t('billing.wizard.payment.genPix') : t('billing.wizard.payment.genBoleto')}
          </Button>
        </div>
      )}

      {hasCharge && pendingNotice && (
        <Alert variant="info" title={pendingNotice.title}>{pendingNotice.message}</Alert>
      )}

      {hasCharge && (
        <OrderPaymentView
          key={order.orderId}
          payment={order}
          hideSuccess
          onFinal={(final) => { if (final.status === 'paid') onPaid(final); }}
          onCancel={canCancelCharge && !confirmingCancel ? () => setConfirmingCancel(true) : undefined}
          onRegenerate={onSwitchMethod}
          dueOn={dueOn}
        />
      )}

      {isPendingRenewal && (
        <p className="text-sm text-muted-foreground" data-testid="renewal-cancel-hint">
          {t('billing.wizard.payment.renewalCancelHint')}{' '}
          <Link to={CANCEL_SUBSCRIPTION_URL} className="font-medium text-primary underline-offset-4 hover:underline">
            {t('billing.wizard.payment.cancelSubscription')}
          </Link>
        </p>
      )}

      {hasCharge && confirmingCancel && (
        <div className="flex flex-col gap-3 rounded-lg border border-danger/40 bg-danger-subtle p-4" data-testid="cancel-charge-confirm">
          <h3 ref={cancelTitleRef} tabIndex={-1} className="font-semibold outline-none">{t('billing.wizard.payment.cancelTitle')}</h3>
          <p className="text-sm">{t('billing.wizard.payment.cancelText')}</p>
          <div className="flex flex-wrap gap-2">
            <Button variant="danger" size="sm" loading={canceling} onClick={() => { void cancelCharge(); }}>
              {t('billing.wizard.payment.cancelCharge')}
            </Button>
            <Button variant="outline" size="sm" disabled={canceling} onClick={() => setConfirmingCancel(false)}>
              {t('billing.wizard.payment.keepCharge')}
            </Button>
          </div>
        </div>
      )}
    </WizardPanel>
  );
});
PaymentStep.displayName = 'PaymentStep';

export default PaymentStep;
