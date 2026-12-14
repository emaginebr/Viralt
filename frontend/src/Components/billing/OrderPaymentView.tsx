import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faCalendarDay, faCircleCheck } from '@fortawesome/free-solid-svg-icons';
import type { PaymentCheckout } from '../../types/billing';
import { usePaymentStatus, type PaymentPollState } from '../../hooks/usePaymentStatus';
import { Alert, Button, Spinner } from '../ui';
import { PixPanel } from './PixPanel';
import { BoletoPanel } from './BoletoPanel';

export const ACCOUNT_PLAN_URL = '/account/plan';

export interface PaymentWaitingProps {
  state: PaymentPollState;
  onRestart: () => void;
  /** "Cancelar este pagamento" (first payment / upgrade only). */
  onCancel?: () => void;
  canceling?: boolean;
  /** Hides the "Ir para Plano e pagamentos" link (already on that page). */
  hidePlanLink?: boolean;
  /** Formatted due date of a monthly charge not yet due (feature 019): calm "vence em" note, no spinner. */
  dueOn?: string | null;
}

/** "Aguardando a confirmação" (docs/design/pricing.md §4.9): live region while polling. */
export const PaymentWaiting = ({ state, onRestart, onCancel, canceling = false, hidePlanLink = false, dueOn = null }: PaymentWaitingProps) => {
  const { t } = useTranslation();
  if (dueOn) {
    return (
      <div role="status" aria-live="polite" className="flex items-start gap-3 rounded-lg bg-muted p-4 text-sm" data-testid="renewal-due-note">
        <FontAwesomeIcon icon={faCalendarDay} aria-hidden="true" className="mt-0.5 text-muted-foreground" />
        <div>
          <p className="font-semibold">{t('billing.waiting.dueTitle', { date: dueOn })}</p>
          <p className="text-muted-foreground">{t('billing.waiting.dueText')}</p>
        </div>
      </div>
    );
  }
  if (state === 'timeout') {
    return (
      <Alert variant="info" title={t('billing.waiting.timeoutTitle')}>
        <p>{t('billing.waiting.timeoutText')}</p>
        <div className="mt-2 flex flex-wrap gap-2">
          <Button variant="ghost" size="sm" onClick={onRestart}>{t('billing.waiting.checkAgain')}</Button>
          {!hidePlanLink && (
            <Button asChild variant="outline" size="sm">
              <Link to={ACCOUNT_PLAN_URL}>{t('billing.goToPlan')}</Link>
            </Button>
          )}
        </div>
      </Alert>
    );
  }
  return (
    <div className="flex flex-col gap-2 rounded-lg bg-info-subtle p-4 text-sm">
      <div role="status" aria-live="polite" className="flex items-start gap-3">
        <Spinner size="sm" className="mt-0.5" decorative />
        <div>
          <p className="font-semibold">{t('billing.waiting.title')}</p>
          <p className="text-muted-foreground">{t('billing.waiting.text')}</p>
        </div>
      </div>
      {onCancel && (
        <Button variant="ghost" size="sm" className="self-start" onClick={onCancel} loading={canceling}>
          {t('billing.waiting.cancel')}
        </Button>
      )}
    </div>
  );
};

/** Final statuses (docs/design/pricing.md §4.7/§4.10/§4.11). */
const FinalStatusAlert = ({ payment, onRegenerate }: { payment: PaymentCheckout; onRegenerate?: () => void }) => {
  const { t } = useTranslation();
  if (payment.status === 'paid') {
    return (
      <div role="status" className="flex flex-col items-center gap-3 rounded-lg bg-success-subtle p-6 text-center">
        <FontAwesomeIcon icon={faCircleCheck} aria-hidden="true" className="text-4xl text-success" />
        <p className="font-display text-xl font-bold">{t('billing.success.title')}</p>
      </div>
    );
  }
  const variant = payment.status === 'refused' ? 'danger' : payment.status === 'expired' || payment.status === 'review' ? 'warning' : 'info';
  const expiredPix = payment.status === 'expired' && payment.method === 'pix';
  return (
    <Alert
      variant={variant}
      title={expiredPix ? t('billing.pix.expired') : t(`billing.finalStatus.${payment.status}.title`)}
    >
      <p>{payment.message ?? t(`billing.finalStatus.${payment.status}.text`)}</p>
      {payment.status === 'expired' && onRegenerate && (
        <Button variant="primary" size="sm" className="mt-2" onClick={onRegenerate}>
          {payment.method === 'boleto' ? t('billing.boleto.regenerate') : t('billing.pix.regenerate')}
        </Button>
      )}
    </Alert>
  );
};

export interface OrderPaymentViewProps {
  payment: PaymentCheckout;
  /** Called once when the payment reaches a final status. */
  onFinal?: (payment: PaymentCheckout) => void;
  /** Hide the success block (the checkout renders its own success screen). */
  hideSuccess?: boolean;
  onCancel?: () => void;
  canceling?: boolean;
  /** "Gerar novo PIX/boleto" after it expired. */
  onRegenerate?: () => void;
  hidePlanLink?: boolean;
  /** Formatted due date when the order is a monthly charge not yet due (feature 019). */
  dueOn?: string | null;
}

/**
 * Pending payment of an order: PIX or boleto panel + polling `GET orders/{id}/payment` every 3 s
 * (up to 30 min), then the final status. Used by the checkout and by "Ver pagamento" in the plan page.
 */
export const OrderPaymentView = ({
  payment: initial,
  onFinal,
  hideSuccess = false,
  onCancel,
  canceling,
  onRegenerate,
  hidePlanLink,
  dueOn,
}: OrderPaymentViewProps) => {
  const { payment: current, state, restart } = usePaymentStatus({ orderId: initial.orderId, initial, onFinal });
  const payment = current ?? initial;

  if (payment.status !== 'pending') {
    if (payment.status === 'paid' && hideSuccess) return null;
    return <FinalStatusAlert payment={payment} onRegenerate={onRegenerate} />;
  }

  return (
    <div className="flex flex-col gap-4">
      {payment.pix && <PixPanel pix={payment.pix} amount={payment.amount} />}
      {payment.boleto && (
        <BoletoPanel orderId={payment.orderId} boleto={payment.boleto} amount={payment.amount} dueDate={payment.dueDate} />
      )}
      <PaymentWaiting state={state} onRestart={restart} onCancel={onCancel} canceling={canceling} hidePlanLink={hidePlanLink} dueOn={dueOn} />
    </div>
  );
};

export default OrderPaymentView;
