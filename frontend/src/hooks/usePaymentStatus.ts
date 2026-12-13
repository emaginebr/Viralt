import { useCallback, useEffect, useRef, useState } from 'react';
import { useBilling } from './useBilling';
import { isFinalOrderStatus, type PaymentCheckout } from '../types/billing';

/** Polling interval and limit (payment skill: every 3 s, up to 30 min). */
export const PAYMENT_POLL_INTERVAL_MS = 3000;
export const PAYMENT_POLL_TIMEOUT_MS = 30 * 60 * 1000;

export type PaymentPollState = 'idle' | 'polling' | 'done' | 'timeout';

interface UsePaymentStatusOptions {
  /** Order to watch; null = no polling. */
  orderId: number | null;
  /** Payment already known (checkout answer); the polling starts only while it is `pending`. */
  initial?: PaymentCheckout | null;
  /** Called once when the status leaves `pending` (paid, refused, expired…). */
  onFinal?: (payment: PaymentCheckout) => void;
  intervalMs?: number;
  timeoutMs?: number;
}

/**
 * Watches `GET api/Billing/orders/{id}/payment` every 3 s while the order is `pending`, for up to
 * 30 min; stops on a final status, on unmount and while the tab is hidden (resumes when visible).
 * Network errors of one tick are ignored (the next tick tries again).
 */
export const usePaymentStatus = ({
  orderId,
  initial = null,
  onFinal,
  intervalMs = PAYMENT_POLL_INTERVAL_MS,
  timeoutMs = PAYMENT_POLL_TIMEOUT_MS,
}: UsePaymentStatusOptions) => {
  const { getOrderPayment } = useBilling();
  const [payment, setPayment] = useState<PaymentCheckout | null>(initial);
  const [state, setState] = useState<PaymentPollState>('idle');
  const [restartKey, setRestartKey] = useState<number>(0);
  const onFinalRef = useRef(onFinal);
  onFinalRef.current = onFinal;
  const initialStatus = initial?.status ?? 'pending';

  useEffect(() => {
    setPayment(initial);
    // Only a new order resets the known payment.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [orderId]);

  useEffect(() => {
    if (orderId === null) {
      setState('idle');
      return undefined;
    }
    if (isFinalOrderStatus(initialStatus)) {
      setState('done');
      return undefined;
    }
    let cancelled = false;
    let timer: ReturnType<typeof setTimeout> | null = null;
    const startedAt = Date.now();
    setState('polling');

    const tick = async (): Promise<void> => {
      if (cancelled) return;
      if (Date.now() - startedAt >= timeoutMs) {
        setState('timeout');
        return;
      }
      if (typeof document !== 'undefined' && document.visibilityState === 'hidden') {
        schedule();
        return;
      }
      try {
        const result = await getOrderPayment(orderId);
        if (cancelled) return;
        const next = result.payment;
        if (next) {
          setPayment(next);
          if (isFinalOrderStatus(next.status)) {
            setState('done');
            onFinalRef.current?.(next);
            return;
          }
        }
      } catch {
        // Network or server hiccup: try again on the next tick.
      }
      schedule();
    };

    function schedule(): void {
      if (cancelled) return;
      timer = setTimeout(() => { void tick(); }, intervalMs);
    }

    schedule();
    return () => {
      cancelled = true;
      if (timer) clearTimeout(timer);
    };
  }, [orderId, initialStatus, getOrderPayment, intervalMs, timeoutMs, restartKey]);

  /** Starts a new 30-minute window (after a timeout). */
  const restart = useCallback(() => setRestartKey((key) => key + 1), []);

  return { payment, state, restart };
};

export default usePaymentStatus;
