import type { TFunction } from 'i18next';
import { parseUtcDate } from '../../Services/apiHelpers';
import { cardBrandLabel } from '../../Services/paymentRules';
import type { BadgeVariant } from '../ui/Badge';
import type { OrderKind, OrderPaymentStatus, PaymentMethod, SavedCardInfo, SubscriptionInfo } from '../../types/billing';

const DATE_ONLY = /^(\d{4})-(\d{2})-(\d{2})$/;

/** Milliseconds of an API date: `YYYY-MM-DD` is a calendar day (local); the rest is UTC. */
export const billingTime = (value: string | null | undefined): number => {
  if (!value) return Number.NaN;
  const match = DATE_ONLY.exec(value);
  if (match) return new Date(Number(match[1]), Number(match[2]) - 1, Number(match[3])).getTime();
  return parseUtcDate(value);
};

/** "08/01/2027" in the UI language; empty for missing/invalid values. */
export const formatBillingDate = (value: string | null | undefined, locale: string): string => {
  const time = billingTime(value);
  if (Number.isNaN(time)) return '';
  return new Intl.DateTimeFormat(locale, { day: '2-digit', month: '2-digit', year: 'numeric' }).format(time);
};

/** "12/12/2026 23:59" in the UI language. */
export const formatBillingDateTime = (value: string | null | undefined, locale: string): string => {
  const time = billingTime(value);
  if (Number.isNaN(time)) return '';
  return new Intl.DateTimeFormat(locale, {
    day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit',
  }).format(time);
};

/** Badge of an order status (docs/design/pricing.md §3.8). */
export const orderStatusBadge: Record<OrderPaymentStatus, BadgeVariant> = {
  paid: 'success',
  pending: 'info',
  refused: 'danger',
  expired: 'neutral',
  canceled: 'neutral',
  not_charged: 'neutral',
  refunded: 'warning',
  review: 'warning',
};

/** "PIX", "Boleto", "Cartão de crédito". */
export const paymentMethodLabel = (t: TFunction, method: PaymentMethod | null | undefined): string =>
  (method ? t(`billing.methods.${method}`) : '');

/** "Visa •••• 4242" (visual text; pair with `cardSrLabel` for screen readers). */
export const cardLabel = (t: TFunction, card: Pick<SavedCardInfo, 'brand' | 'last4'>): string =>
  `${cardBrandLabel(card.brand, t('billing.card.genericBrand'))} •••• ${card.last4}`;

/** "Visa terminado em 4242". */
export const cardSrLabel = (t: TFunction, card: Pick<SavedCardInfo, 'brand' | 'last4'>): string =>
  t('billing.card.srLabel', { brand: cardBrandLabel(card.brand, t('billing.card.genericBrand')), last4: card.last4 });

/**
 * The pending order is the renewal of the next monthly charge, already inside the notice window
 * (feature 019): `pendingOrderId` only carries a renewal once it is due soon, and the server sets
 * `nextChargeOrderId` to that same renewal. Overdue is handled before this check by the callers.
 */
export const isRenewalDue = (subscription: SubscriptionInfo): boolean =>
  subscription.pendingOrderId !== null && subscription.pendingOrderId === subscription.nextChargeOrderId;

/** "Pagar adiantado": the next charge is an already generated PIX/boleto renewal (feature 019). */
export const canPayNextChargeEarly = (subscription: SubscriptionInfo): boolean =>
  subscription.nextChargeOrderId !== null
  && subscription.paymentMethod !== 'credit_card'
  && !subscription.cancelAtPeriodEnd;

/** Subscription states of the account plan page (docs/design/pricing.md §3.2/§3.3). */
export type SubscriptionBadge = { variant: BadgeVariant; key: 'active' | 'overdue' | 'canceled' | 'pending' } | null;

export const subscriptionBadge = (subscription: SubscriptionInfo): SubscriptionBadge => {
  if (subscription.planKey === 'free' && subscription.status !== 'pending') return null;
  if (subscription.overdue || subscription.status === 'overdue') return { variant: 'danger', key: 'overdue' };
  if (subscription.cancelAtPeriodEnd || subscription.status === 'canceled') return { variant: 'warning', key: 'canceled' };
  if (subscription.status === 'pending') return { variant: 'info', key: 'pending' };
  if (subscription.status === 'active') return { variant: 'success', key: 'active' };
  return null;
};

/**
 * A monthly charge (renewal) waiting for payment whose due date has not passed yet (feature 019):
 * it is shown as "Vence em {data}", never as a pending or overdue payment.
 */
export const isRenewalNotYetDue = (
  order: { kind: OrderKind; status: OrderPaymentStatus; dueDate: string | null },
  now: Date = new Date(),
): boolean => {
  if (order.kind !== 'renewal' || order.status !== 'pending') return false;
  const due = billingTime(order.dueDate);
  if (Number.isNaN(due)) return false;
  return due >= new Date(now.getFullYear(), now.getMonth(), now.getDate()).getTime();
};
