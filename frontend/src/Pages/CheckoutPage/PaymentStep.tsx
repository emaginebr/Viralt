import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faBarcode, faCreditCard, faQrcode, faWallet } from '@fortawesome/free-solid-svg-icons';
import type {
  BillingProfile,
  CardHolderInput,
  CreditCardInput,
  PaymentCheckout,
  PaymentMethod,
  PaymentRequest,
  PlanKey,
  SavedCardInfo,
} from '../../types/billing';
import { useBilling } from '../../hooks/useBilling';
import { useAuth } from '../../hooks/useAuth';
import { Alert, Button, Radio, RadioGroup } from '../../Components/ui';
import { CreditCardForm } from '../../Components/billing/CreditCardForm';
import { SavedCardOption } from '../../Components/billing/SavedCardOption';
import { formatBrl } from '../../Components/billing/planFormat';
import { cardLabel } from '../../Components/billing/billingFormat';
import { toBillingError, type BillingErrorView } from '../../Components/billing/billingErrors';

type MethodTile = 'saved' | PaymentMethod;

export interface PaymentStepProps {
  planKey: PlanKey;
  amount: number;
  methods: PaymentMethod[];
  paymentsEnabled: boolean;
  savedCard: SavedCardInfo | null;
  /** Saved card no longer usable: reload it from the API. */
  onSavedCardGone: () => void;
  profile: BillingProfile | null;
  /** Raw CPF/CNPJ typed in this session (step 1), to fill the card holder; never persisted. */
  payerDocument: string | null;
  /** Preferred method (e.g. "Gerar novo PIX" after it expired). */
  initialMethod?: PaymentMethod | null;
  /** The order answered by the API (paid, pending PIX/boleto, card under analysis). */
  onResult: (payment: PaymentCheckout) => void;
  /** 400 `billing_profile_required`: go back to the payer data (with the method to preselect after). */
  onProfileRequired: (view: BillingErrorView, method: PaymentMethod | null) => void;
  /** 409 `payment_pending` / `subscription_pending`: show the order already waiting; false when it could not be loaded. */
  onPendingOrder: (view: BillingErrorView) => Promise<boolean>;
}

const METHOD_ICONS = { saved: faWallet, credit_card: faCreditCard, pix: faQrcode, boleto: faBarcode } as const;

/**
 * Step 2 "Pagamento" (docs/design/pricing.md §4.4–§4.6): method tiles (saved card first), the card
 * form or the "Gerar PIX/boleto" button, and the refusals by code (§4.11). No redirect, no frame.
 */
export const PaymentStep = ({
  planKey,
  amount,
  methods,
  paymentsEnabled,
  savedCard,
  onSavedCardGone,
  profile,
  payerDocument,
  initialMethod = null,
  onResult,
  onProfileRequired,
  onPendingOrder,
}: PaymentStepProps) => {
  const { t } = useTranslation();
  const { user } = useAuth();
  const { subscribe } = useBilling();
  const cardEnabled = methods.includes('credit_card');
  const tiles: MethodTile[] = [
    ...(savedCard && cardEnabled ? (['saved'] as MethodTile[]) : []),
    ...methods,
  ];
  const [method, setMethod] = useState<MethodTile | null>(
    initialMethod && methods.includes(initialMethod) ? initialMethod : tiles[0] ?? null,
  );
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<BillingErrorView | null>(null);
  const [unavailable, setUnavailable] = useState(!paymentsEnabled);
  const errorRef = useRef<HTMLDivElement>(null);

  // Keep the selection valid when the saved card disappears.
  useEffect(() => {
    if (method === 'saved' && !savedCard) setMethod(cardEnabled ? 'credit_card' : methods[0] ?? null);
  }, [method, savedCard, cardEnabled, methods]);

  useEffect(() => { if (error) errorRef.current?.focus(); }, [error]);

  const amountLabel = formatBrl(amount);
  const disabled = unavailable || submitting;

  const pay = async (request: PaymentRequest): Promise<void> => {
    setSubmitting(true);
    setError(null);
    try {
      const result = await subscribe(planKey, request);
      if (!result.payment) throw new Error(result.mensagem ?? '');
      if (result.payment.status === 'refused') {
        setError({ kind: 'refused', title: t('billing.errors.refusedTitle'), message: result.payment.message ?? t('billing.errors.refusedText'), details: [] });
        if (request.method === 'credit_card' && 'useSavedCard' in request) setMethod('credit_card');
        return;
      }
      if (result.payment.cardSaved === false) toast.warning(result.payment.cardSavedMessage ?? t('billing.card.notSaved'));
      onResult(result.payment);
    } catch (err) {
      const view = toBillingError(t, err);
      switch (view.kind) {
        case 'refused':
          if (request.method === 'credit_card' && 'useSavedCard' in request) setMethod('credit_card');
          setError(view);
          break;
        case 'savedCardUnavailable':
          onSavedCardGone();
          setMethod('credit_card');
          setError(view);
          break;
        case 'unavailable':
          setUnavailable(true);
          break;
        case 'profileRequired':
          onProfileRequired(view, request.method);
          break;
        case 'paymentPending':
        case 'subscriptionPending':
          if (!(await onPendingOrder(view))) setError(view);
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

  const tileLabel = (tile: MethodTile): string =>
    tile === 'saved' && savedCard ? cardLabel(t, savedCard) : t(`billing.methods.${tile}`);
  const tileHint = (tile: MethodTile): string => t(`billing.checkout.methodHints.${tile}`);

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

  return (
    <div className="flex flex-col gap-5">
      {unavailable && (
        <Alert variant="warning" title={t('billing.errors.unavailableTitle')}>
          {t('billing.errors.unavailableText')}
        </Alert>
      )}

      {tiles.length > 0 && (
        <RadioGroup legend={t('billing.checkout.methodLegend')}>
          <div className="grid gap-3 sm:grid-cols-2">
            {tiles.map((tile) => (
              <Radio
                key={tile}
                name="checkout-method"
                variant="card"
                value={tile}
                checked={method === tile}
                disabled={disabled}
                onChange={() => { setMethod(tile); setError(null); }}
                label={(
                  <span className="flex items-center gap-2 font-semibold">
                    <FontAwesomeIcon icon={METHOD_ICONS[tile]} aria-hidden="true" className="text-muted-foreground" />
                    {tileLabel(tile)}
                  </span>
                )}
                description={tileHint(tile)}
              />
            ))}
          </div>
        </RadioGroup>
      )}

      {method !== 'credit_card' && errorAlert}

      {method === 'saved' && savedCard && (
        <SavedCardOption
          card={savedCard}
          amountLabel={t('billing.savedCard.payWith', { amount: amountLabel, card: cardLabel(t, savedCard) })}
          submitting={submitting}
          disabled={disabled}
          onPay={() => { void pay({ method: 'credit_card', useSavedCard: true }); }}
          onUseAnother={() => { setMethod('credit_card'); setError(null); }}
        />
      )}

      {method === 'credit_card' && (
        <CreditCardForm
          submitLabel={t('billing.checkout.payAmount', { amount: amountLabel })}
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

      {(method === 'pix' || method === 'boleto') && (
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
            {method === 'pix' ? t('billing.checkout.generatePix') : t('billing.checkout.generateBoleto')}
          </Button>
        </div>
      )}
    </div>
  );
};

export default PaymentStep;
