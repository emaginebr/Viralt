import type { TFunction } from 'i18next';
import { ApiError } from '../../Services/apiHelpers';
import { BillingApiError } from '../../Services/billingService';
import { BILLING_CODES, type PaymentCheckout, type PlanKey } from '../../types/billing';

export type BillingErrorKind =
  | 'refused'
  | 'savedCardUnavailable'
  | 'paymentRequired'
  | 'profileRequired'
  | 'paymentPending'
  | 'subscriptionPending'
  | 'rateLimited'
  | 'unavailable'
  | 'session'
  | 'ownerOnly'
  | 'validation'
  | 'generic';

export interface BillingErrorView {
  kind: BillingErrorKind;
  title: string;
  /** API message (fixed, neutral texts) or the local default. */
  message: string;
  /** Field messages of a 400. */
  details: string[];
  /** Order of a `payment_refused` / `payment_pending` (when the body carries it). */
  payment?: PaymentCheckout | null;
  /** Order waiting for payment (`subscription_pending`, or the order of a `payment_pending`). */
  pendingOrderId?: number | null;
  /** Target plan of a `payment_required`. */
  planKey?: PlanKey | null;
}

/**
 * Maps a failure of the payment routes to what the screen shows (docs/design/pricing.md §4.11).
 * The API messages are fixed and neutral (the provider never appears), so they can be shown as is.
 */
export const toBillingError = (t: TFunction, error: unknown): BillingErrorView => {
  const api = error instanceof ApiError ? error : null;
  const apiMessage = api?.message && !api.message.startsWith('{') ? api.message : null;
  const details = api?.erros?.filter((item) => item && item !== apiMessage) ?? [];
  const billing = error instanceof BillingApiError ? error : null;
  const view = (kind: BillingErrorKind, title: string, fallback: string): BillingErrorView =>
    ({ kind, title, message: apiMessage ?? fallback, details });
  const fixed = (kind: BillingErrorKind, title: string, message: string): BillingErrorView =>
    ({ kind, title, message, details: [] });

  if (api?.status === 429) {
    const minutes = api.retryAfterSeconds ? Math.max(1, Math.ceil(api.retryAfterSeconds / 60)) : null;
    return fixed('rateLimited', t('billing.errors.rateLimitedTitle'),
      minutes ? t('billing.errors.rateLimitedWait', { minutes }) : t('billing.errors.rateLimitedText'));
  }

  switch (api?.code) {
    case BILLING_CODES.paymentRefused:
      return { ...view('refused', t('billing.errors.refusedTitle'), t('billing.errors.refusedText')), payment: billing?.payment ?? null };
    case BILLING_CODES.savedCardUnavailable:
      return { ...view('savedCardUnavailable', t('billing.errors.savedCardTitle'), t('billing.errors.savedCardText')), message: t('billing.errors.savedCardText') };
    case BILLING_CODES.paymentRequired:
      return { ...view('paymentRequired', t('billing.errors.paymentRequiredTitle'), t('billing.errors.paymentRequiredText')), planKey: billing?.planKey ?? null };
    case BILLING_CODES.billingProfileRequired:
      return fixed('profileRequired', t('billing.errors.profileRequiredTitle'), t('billing.errors.profileRequiredText'));
    case BILLING_CODES.paymentPending:
      return {
        ...fixed('paymentPending', t('billing.errors.paymentPendingTitle'), t('billing.errors.paymentPendingText')),
        payment: billing?.payment ?? null,
        pendingOrderId: billing?.payment?.orderId ?? billing?.pendingOrderId ?? null,
      };
    case BILLING_CODES.subscriptionPending:
      return {
        ...fixed('subscriptionPending', t('billing.errors.subscriptionPendingTitle'), t('billing.errors.subscriptionPendingText')),
        pendingOrderId: billing?.pendingOrderId ?? null,
      };
    case BILLING_CODES.paymentsUnavailable:
      return view('unavailable', t('billing.errors.unavailableTitle'), t('billing.errors.unavailableText'));
    case 'INTERACTIVE_SESSION_REQUIRED':
    case 'EMAIL_NOT_CONFIRMED':
      return view('session', t('billing.errors.genericTitle'), t('billing.errors.genericText'));
    case 'ACCESS_OWNER_REQUIRED':
      return view('ownerOnly', t('billing.errors.genericTitle'), t('billing.errors.ownerOnly'));
    default:
      break;
  }
  if (api?.status === 503) return view('unavailable', t('billing.errors.unavailableTitle'), t('billing.errors.unavailableText'));
  if (api?.status === 400) return view('validation', t('billing.errors.validationTitle'), t('billing.errors.genericText'));
  return view('generic', t('billing.errors.genericTitle'), t('billing.errors.genericText'));
};
