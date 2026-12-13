import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import type { PaymentCheckout } from '../../types/billing';
import { useBilling } from '../../hooks/useBilling';
import { Alert, Modal, SkeletonCard } from '../../Components/ui';
import { OrderPaymentView } from '../../Components/billing/OrderPaymentView';
import { toBillingError } from '../../Components/billing/billingErrors';

export interface PaymentModalProps {
  orderId: number | null;
  onClose: () => void;
  /** Called when the order reaches a final status (e.g. paid → reload the subscription). */
  onFinal: (payment: PaymentCheckout) => void;
}

/**
 * "Ver pagamento" / "Pagar agora" (docs/design/pricing.md §3.2 and §3.8): loads
 * `GET api/Billing/orders/{id}/payment` and shows the PIX/boleto with the polling, in a modal.
 */
export const PaymentModal = ({ orderId, onClose, onFinal }: PaymentModalProps) => {
  const { t } = useTranslation();
  const { getOrderPayment } = useBilling();
  const [payment, setPayment] = useState<PaymentCheckout | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (orderId === null) { setPayment(null); setError(null); return; }
    let active = true;
    setPayment(null);
    setError(null);
    getOrderPayment(orderId)
      .then((result) => {
        if (!active) return;
        if (result.payment) setPayment(result.payment);
        else setError(result.mensagem ?? t('billing.errors.genericText'));
      })
      .catch((err: unknown) => { if (active) setError(toBillingError(t, err).message); });
    return () => { active = false; };
  }, [orderId, getOrderPayment, t]);

  return (
    <Modal
      open={orderId !== null}
      onOpenChange={(open) => { if (!open) onClose(); }}
      title={t('billing.paymentModal.title')}
      size="lg"
    >
      {error && <Alert variant="danger">{error}</Alert>}
      {!error && !payment && <SkeletonCard />}
      {payment && <OrderPaymentView payment={payment} onFinal={onFinal} />}
    </Modal>
  );
};

export default PaymentModal;
