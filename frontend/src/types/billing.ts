/**
 * Billing Types — plans, subscription and payments of the account (feature 017,
 * feature 017 contracts/api-billing.md, `api/Billing`). The payment provider never appears.
 */

/** Plan keys, in the fixed display order (FR-002). */
export type PlanKey = 'free' | 'basic' | 'business' | 'enterprise';

export const PLAN_KEYS: readonly PlanKey[] = ['free', 'basic', 'business', 'enterprise'];

/** Limits of a plan (`null` = unlimited). */
export interface PlanLimits {
  /** Campaigns of the owner; null = unlimited. */
  campaigns: number | null;
  /** Brands of the owner; null = unlimited. */
  brands: number | null;
  /** True when the plan includes a team (members invited by the owner). */
  team: boolean;
  /** False on Free: only "visit" social actions (Instagram 2 and 53–57 blocked). */
  allSocialActions: boolean;
  /** Personal access tokens / MCP server. */
  mcp: boolean;
  /** "Feito com Viralt" badge on the public pages. */
  viraltBadge: boolean;
}

/** One plan of the catalog (`plans` of `GET api/Billing/plans`). */
export interface PlanInfo {
  key: PlanKey;
  name: string;
  /** Monthly price in BRL (0 on Free). */
  price: number;
  /** Recommended plan (Business). */
  highlight: boolean;
  limits: PlanLimits;
}

/** Payment methods offered at checkout. */
export type PaymentMethod = 'pix' | 'boleto' | 'credit_card';

/** Payment availability (`payments` of `GET api/Billing/plans`). */
export interface PaymentsInfo {
  /** False when payments are off (no provider key): paid buttons are disabled. */
  enabled: boolean;
  methods: PaymentMethod[];
  minimumChargeBrl: number;
}

/** Answer of `GET api/Billing/plans` (anonymous). */
export interface PlanListResult {
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
  plans: PlanInfo[];
  payments: PaymentsInfo;
}

/** Status of the subscription. */
export type SubscriptionStatus =
  | 'none' | 'pending' | 'active' | 'overdue' | 'canceled' | 'expired' | 'replaced' | 'failed';

/** Usage of the account against the plan limits. */
export interface PlanUsage {
  campaigns: number;
  brands: number;
  members: number;
}

/** Plan and subscription of the signed-in account (`GET api/Billing/subscription`). */
export interface SubscriptionInfo {
  /** Effective plan. */
  planKey: PlanKey;
  /** End of the paid coverage (UTC, no zone designator); null on Free. */
  planRenewsAt: string | null;
  status: SubscriptionStatus;
  /** `monthly` (the only cycle for now). */
  billingCycle: string | null;
  nextDueDate: string | null;
  nextChargeAmount: number | null;
  paymentMethod: PaymentMethod | null;
  /** Card of the subscription (brand and last 4 digits only), when paid by card. */
  card: SavedCardInfo | null;
  scheduledPlanKey: PlanKey | null;
  cancelAtPeriodEnd: boolean;
  /** A renewal is unpaid but still inside the tolerance. */
  overdue: boolean;
  /**
   * Pending order that needs attention (first payment, upgrade, or a renewal inside the notice
   * window). A renewal due later is not here: it is the next charge (`nextChargeOrderId`, feature 019).
   */
  pendingOrderId: number | null;
  /** Renewal already generated that pays the next monthly charge (can be paid in advance); null otherwise. */
  nextChargeOrderId: number | null;
  usage: PlanUsage;
  limits: PlanLimits;
}

/** Answer of `GET api/Billing/subscription`. */
export interface SubscriptionResult {
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
  subscription: SubscriptionInfo | null;
}

/** Kind of a plan change. */
export type PlanChangeKind = 'upgrade' | 'downgrade' | 'same';

/** Preview of a plan change (`GET api/Billing/plan/preview?planKey=`). */
export interface PlanPreviewInfo {
  changeKind: PlanChangeKind;
  listAmount: number;
  prorationCredit: number;
  prorationDays: number;
  totalAmount: number;
  minimumApplied: boolean;
  effectiveAt: string | null;
  nextChargeAmount: number | null;
  nextChargeDate: string | null;
}

export interface PlanPreviewResult {
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
  preview: PlanPreviewInfo | null;
}

/** Card saved with consent (`GET api/Billing/saved-card`): only brand and last 4 digits. */
export interface SavedCardInfo {
  brand: string;
  last4: string;
  createdAt: string;
}

export interface SavedCardResult {
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
  card: SavedCardInfo | null;
  /**
   * `PUT api/Billing/subscription/card` with `saveCard`: true saved; false not possible (the card of
   * the subscription was still changed — show `cardSavedMessage`); null otherwise.
   */
  cardSaved?: boolean | null;
  cardSavedMessage?: string | null;
}

/**
 * Status of an order as shown to the user (`CheckoutStatuses` of the API): `paid` is the only one
 * that releases the plan; `pending` keeps the polling; the others are final.
 */
export type OrderPaymentStatus =
  | 'not_charged' | 'pending' | 'paid' | 'refused' | 'expired' | 'canceled' | 'refunded' | 'review';

export const ORDER_PAYMENT_STATUSES: readonly OrderPaymentStatus[] = [
  'not_charged', 'pending', 'paid', 'refused', 'expired', 'canceled', 'refunded', 'review',
];

/** Statuses after which the polling stops (everything but `pending`). */
export const isFinalOrderStatus = (status: OrderPaymentStatus): boolean => status !== 'pending';

/** Kind of an order (`OrderKinds` of the API). */
export type OrderKind = 'subscription' | 'renewal' | 'upgrade';

/** Order of the payment history (`GET api/Billing/orders`). */
export interface BillingOrder {
  orderId: number;
  kind: OrderKind;
  planKey: PlanKey | null;
  amount: number;
  paymentMethod: PaymentMethod | null;
  status: OrderPaymentStatus;
  dueDate: string | null;
  paidAt: string | null;
  createdAt: string;
  /** Pending renewal due beyond the notice window: the next charge, not a pending payment (feature 019). */
  upcoming: boolean;
  /** The server accepts "Cancelar cobrança" (pending first payment/upgrade by PIX or boleto). */
  canCancel: boolean;
}

export interface BillingOrderListResult {
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
  items: BillingOrder[];
  hasMore: boolean;
}

/** Body of `PUT api/Billing/plan` (downgrade / undo of a scheduled change). */
export interface PlanChangeInfo {
  planKey: PlanKey;
}

/** Status-only answer of the billing actions. */
export interface BillingStatusResult {
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
}

/* ------------------------------------------------------------------
 * Checkout (T023/T027). Card data types are transport-only: they live in the local state of the
 * card form for one request and are never kept in a Context, storage, URL or log.
 * ------------------------------------------------------------------ */

/** Payer data of the owner (`GET/PUT api/Billing/profile`); `cpfCnpj` comes masked on read. */
export interface BillingProfile {
  name: string;
  cpfCnpj: string;
}

export interface BillingProfileResult {
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
  /** null = the owner never paid (asked on the first payment). */
  profile: BillingProfile | null;
}

/** Card typed at checkout (`creditCard` of `PaymentInfo`). Transport only. */
export interface CreditCardInput {
  holderName: string;
  number: string;
  expiryMonth: string;
  expiryYear: string;
  ccv: string;
}

/** Card holder (`creditCardHolder` of `PaymentInfo`). Transport only. */
export interface CardHolderInput {
  name: string;
  email: string;
  cpfCnpj: string;
  postalCode: string;
  addressNumber: string;
  phone: string;
}

/** Payment input (`payment` of `POST api/Billing/subscription`). */
export type PaymentRequest =
  | { method: 'pix' }
  | { method: 'boleto' }
  | { method: 'credit_card'; useSavedCard: true }
  | { method: 'credit_card'; creditCard: CreditCardInput; creditCardHolder: CardHolderInput; saveCard: boolean };

/** PIX of a pending order. */
export interface CheckoutPix {
  /** `data:image/png;base64,...` from the API. */
  qrCodeImage: string;
  copyPaste: string;
  expiresAt: string | null;
}

/** Boleto of a pending order; `pdfUrl` is always an address of the API itself. */
export interface CheckoutBoleto {
  digitableLine: string;
  pdfUrl: string | null;
}

/** Payment of an order (`PaymentCheckoutInfo`): the checkout answer and the polling answer. */
export interface PaymentCheckout {
  orderId: number;
  /** Kind of the order (feature 019): a renewal cannot be canceled, only the subscription. */
  kind: OrderKind;
  /** Pending renewal due beyond the notice window (feature 019). */
  upcoming: boolean;
  /** The server accepts "Cancelar cobrança" for this order (feature 019). */
  canCancel: boolean;
  status: OrderPaymentStatus;
  method: PaymentMethod | null;
  amount: number;
  listAmount: number;
  prorationCredit: number;
  dueDate: string | null;
  pix: CheckoutPix | null;
  boleto: CheckoutBoleto | null;
  card: SavedCardInfo | null;
  message: string | null;
  /** null without `saveCard`; true saved; false not possible (the purchase went on). */
  cardSaved: boolean | null;
  cardSavedMessage: string | null;
}

export interface PaymentCheckoutResult {
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
  payment: PaymentCheckout | null;
}

/** Error codes of the payment routes (contracts/api-billing.md). */
export const BILLING_CODES = {
  paymentRefused: 'payment_refused',
  paymentRequired: 'payment_required',
  savedCardUnavailable: 'saved_card_unavailable',
  paymentsUnavailable: 'payments_unavailable',
  /** 409: a pending order for the same plan and method (`payment` carries it). */
  paymentPending: 'payment_pending',
  /** 409: another subscription waits for its first payment (`pendingOrderId`). */
  subscriptionPending: 'subscription_pending',
  /** 400: first PIX/boleto without CPF/CNPJ — fill the payer data first. */
  billingProfileRequired: 'billing_profile_required',
} as const;

/** Extra fields of a billing refusal (`BillingErrorResult`). */
export interface BillingErrorDetails {
  /** The order on `payment_refused` / `payment_pending`. */
  payment: PaymentCheckout | null;
  /** The order waiting for payment on `subscription_pending`. */
  pendingOrderId: number | null;
  /** True on 402 `payment_required`. */
  requiresPayment: boolean;
  /** Target plan on `payment_required`. */
  planKey: PlanKey | null;
}

/** `limit` of a 403 `PLAN_LIMIT_REACHED`. */
export type PlanLimitKind = 'campaigns' | 'brands' | 'team' | 'mcp' | 'social';

/** Details of a 403 `PLAN_LIMIT_REACHED` (`{ code, limit, current, max, requiredPlan, mensagem }`). */
export interface PlanLimitInfo {
  /** Null when the API sent an unknown limit. */
  limit: PlanLimitKind | null;
  current: number | null;
  /** Null = unknown. */
  max: number | null;
  requiredPlan: string | null;
}

/** Instagram entry types blocked on Free (FR: only "visit profile", 52, stays allowed). */
export const PAID_ONLY_ENTRY_TYPES: readonly number[] = [2, 53, 54, 55, 56, 57];

/**
 * Static copy of the catalog (FR-002), used only when `GET api/Billing/plans` fails so the home
 * still shows the plans. The API stays the source of truth.
 */
export const FALLBACK_PLANS: readonly PlanInfo[] = [
  {
    key: 'free', name: 'Gratuito', price: 0, highlight: false,
    limits: { campaigns: 1, brands: 1, team: false, allSocialActions: false, mcp: false, viraltBadge: true },
  },
  {
    key: 'basic', name: 'Basic', price: 49.9, highlight: false,
    limits: { campaigns: 10, brands: 3, team: true, allSocialActions: true, mcp: false, viraltBadge: false },
  },
  {
    key: 'business', name: 'Business', price: 99.9, highlight: true,
    limits: { campaigns: null, brands: 10, team: true, allSocialActions: true, mcp: true, viraltBadge: false },
  },
  {
    key: 'enterprise', name: 'Enterprise', price: 199.9, highlight: false,
    limits: { campaigns: null, brands: null, team: true, allSocialActions: true, mcp: true, viraltBadge: false },
  },
];

export const FALLBACK_PAYMENTS: PaymentsInfo = {
  enabled: true,
  methods: ['pix', 'boleto', 'credit_card'],
  minimumChargeBrl: 5,
};
