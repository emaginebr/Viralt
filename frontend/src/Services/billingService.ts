import type {
  BillingErrorDetails,
  BillingOrder,
  BillingOrderListResult,
  BillingProfile,
  BillingProfileResult,
  BillingStatusResult,
  CardHolderInput,
  CreditCardInput,
  OrderKind,
  OrderPaymentStatus,
  PaymentCheckout,
  PaymentCheckoutResult,
  PaymentRequest,
  PaymentMethod,
  PaymentsInfo,
  PlanInfo,
  PlanKey,
  PlanLimits,
  PlanListResult,
  PlanPreviewInfo,
  PlanPreviewResult,
  SavedCardInfo,
  SavedCardResult,
  SubscriptionInfo,
  SubscriptionResult,
  SubscriptionStatus,
} from '../types/billing';
import { FALLBACK_PAYMENTS, ORDER_PAYMENT_STATUSES, PLAN_KEYS } from '../types/billing';
import { ApiError, getApiUrl, getHeaders, handleUnauthorized, panelError, readApiError } from './apiHelpers';

const BILLING_BASE = `${getApiUrl()}/api/Billing`;

interface BillingServiceConfig {
  onUnauthorized?: () => void;
}

type Raw = Record<string, unknown>;

const isObject = (value: unknown): value is Raw => typeof value === 'object' && value !== null && !Array.isArray(value);

const toNumberOrNull = (value: unknown): number | null => {
  if (value === null || value === undefined || value === '') return null;
  const n = Number(value);
  return Number.isFinite(n) ? n : null;
};

const toStringOrNull = (value: unknown): string | null => (typeof value === 'string' && value !== '' ? value : null);

/** Normalizes a plan key (case-insensitive); null when unknown. */
export const toPlanKey = (value: unknown): PlanKey | null => {
  if (typeof value !== 'string') return null;
  const key = value.trim().toLowerCase();
  return (PLAN_KEYS as readonly string[]).includes(key) ? (key as PlanKey) : null;
};

const toLimits = (value: unknown): PlanLimits => {
  const raw = isObject(value) ? value : {};
  return {
    campaigns: toNumberOrNull(raw.campaigns),
    brands: toNumberOrNull(raw.brands),
    team: raw.team === true,
    allSocialActions: raw.allSocialActions === true,
    mcp: raw.mcp === true,
    viraltBadge: raw.viraltBadge !== false,
  };
};

/** Normalizes one plan of the catalog; null when the key is unknown. */
export const toPlanInfo = (value: unknown): PlanInfo | null => {
  if (!isObject(value)) return null;
  const key = toPlanKey(value.key);
  if (!key) return null;
  return {
    key,
    name: typeof value.name === 'string' && value.name ? value.name : key,
    price: toNumberOrNull(value.price) ?? 0,
    highlight: value.highlight === true,
    limits: toLimits(value.limits),
  };
};

const PAYMENT_METHODS: readonly PaymentMethod[] = ['pix', 'boleto', 'credit_card'];
const toPaymentMethod = (value: unknown): PaymentMethod | null =>
  (typeof value === 'string' && (PAYMENT_METHODS as readonly string[]).includes(value) ? (value as PaymentMethod) : null);

const toPayments = (value: unknown): PaymentsInfo => {
  if (!isObject(value)) return { ...FALLBACK_PAYMENTS, enabled: false };
  const methods = Array.isArray(value.methods)
    ? value.methods.map(toPaymentMethod).filter((m): m is PaymentMethod => m !== null)
    : [];
  return {
    enabled: value.enabled === true,
    methods,
    minimumChargeBrl: toNumberOrNull(value.minimumChargeBrl) ?? FALLBACK_PAYMENTS.minimumChargeBrl,
  };
};

const SUBSCRIPTION_STATUSES: readonly SubscriptionStatus[] = [
  'none', 'pending', 'active', 'overdue', 'canceled', 'expired', 'replaced', 'failed',
];

/** Normalizes the subscription (accepts it nested in `subscription` or at the top level). */
export const toSubscription = (value: unknown): SubscriptionInfo | null => {
  if (!isObject(value)) return null;
  const raw = isObject(value.subscription) ? value.subscription : value;
  const planKey = toPlanKey(raw.planKey);
  if (!planKey) return null;
  const status = typeof raw.status === 'string' ? raw.status.toLowerCase() : 'none';
  const usage = isObject(raw.usage) ? raw.usage : {};
  return {
    planKey,
    planRenewsAt: toStringOrNull(raw.planRenewsAt),
    status: (SUBSCRIPTION_STATUSES as readonly string[]).includes(status) ? (status as SubscriptionStatus) : 'none',
    billingCycle: toStringOrNull(raw.billingCycle),
    nextDueDate: toStringOrNull(raw.nextDueDate),
    nextChargeAmount: toNumberOrNull(raw.nextChargeAmount),
    paymentMethod: toPaymentMethod(raw.paymentMethod),
    card: isObject(raw.card) ? toSavedCard(raw.card) : null,
    scheduledPlanKey: toPlanKey(raw.scheduledPlanKey),
    cancelAtPeriodEnd: raw.cancelAtPeriodEnd === true,
    overdue: raw.overdue === true || status === 'overdue',
    pendingOrderId: toNumberOrNull(raw.pendingOrderId),
    nextChargeOrderId: toNumberOrNull(raw.nextChargeOrderId),
    usage: {
      campaigns: toNumberOrNull(usage.campaigns) ?? 0,
      brands: toNumberOrNull(usage.brands) ?? 0,
      members: toNumberOrNull(usage.members) ?? 0,
    },
    limits: toLimits(raw.limits),
  };
};

const toPreview = (value: unknown): PlanPreviewInfo | null => {
  if (!isObject(value)) return null;
  const raw = isObject(value.preview) ? value.preview : value;
  const kind = raw.changeKind;
  return {
    changeKind: kind === 'upgrade' || kind === 'downgrade' ? kind : 'same',
    listAmount: toNumberOrNull(raw.listAmount) ?? 0,
    prorationCredit: toNumberOrNull(raw.prorationCredit) ?? 0,
    prorationDays: toNumberOrNull(raw.prorationDays) ?? 0,
    totalAmount: toNumberOrNull(raw.totalAmount) ?? 0,
    minimumApplied: raw.minimumApplied === true,
    effectiveAt: toStringOrNull(raw.effectiveAt),
    nextChargeAmount: toNumberOrNull(raw.nextChargeAmount),
    nextChargeDate: toStringOrNull(raw.nextChargeDate),
  };
};

const toSavedCard = (value: unknown): SavedCardInfo | null => {
  if (!isObject(value)) return null;
  const raw = isObject(value.card) ? value.card : value;
  if (typeof raw.last4 !== 'string') return null;
  return { brand: typeof raw.brand === 'string' ? raw.brand : '', last4: raw.last4, createdAt: typeof raw.createdAt === 'string' ? raw.createdAt : '' };
};

const toOrderStatus = (value: unknown): OrderPaymentStatus => {
  const status = typeof value === 'string' ? value.toLowerCase() : 'pending';
  return (ORDER_PAYMENT_STATUSES as readonly string[]).includes(status) ? (status as OrderPaymentStatus) : 'pending';
};

const ORDER_KINDS: readonly OrderKind[] = ['subscription', 'renewal', 'upgrade'];
const toOrderKind = (value: unknown): OrderKind => {
  const kind = typeof value === 'string' ? value.toLowerCase() : '';
  return (ORDER_KINDS as readonly string[]).includes(kind) ? (kind as OrderKind) : 'subscription';
};

/**
 * `canCancel` from the server (feature 019); an older API without the field falls back to the same
 * rule the server applies: pending, not a renewal, PIX or boleto.
 */
const toCanCancel = (value: unknown, status: OrderPaymentStatus, kind: OrderKind, method: PaymentMethod | null): boolean =>
  (typeof value === 'boolean'
    ? value
    : status === 'pending' && kind !== 'renewal' && (method === 'pix' || method === 'boleto'));

const toOrder = (value: unknown): BillingOrder | null => {
  if (!isObject(value)) return null;
  const orderId = toNumberOrNull(value.orderId);
  if (orderId === null) return null;
  const kind = toOrderKind(value.kind);
  const status = toOrderStatus(value.status);
  const paymentMethod = toPaymentMethod(value.paymentMethod);
  return {
    orderId,
    kind,
    planKey: toPlanKey(value.planKey),
    amount: toNumberOrNull(value.amount) ?? 0,
    paymentMethod,
    status,
    dueDate: toStringOrNull(value.dueDate),
    paidAt: toStringOrNull(value.paidAt),
    createdAt: typeof value.createdAt === 'string' ? value.createdAt : '',
    upcoming: value.upcoming === true,
    canCancel: toCanCancel(value.canCancel, status, kind, paymentMethod),
  };
};

const toProfile = (value: unknown): BillingProfile | null => {
  if (!isObject(value)) return null;
  const raw = 'profile' in value ? value.profile : value;
  if (!isObject(raw)) return null;
  const name = typeof raw.name === 'string' ? raw.name : '';
  const cpfCnpj = typeof raw.cpfCnpj === 'string' ? raw.cpfCnpj : '';
  return name || cpfCnpj ? { name, cpfCnpj } : null;
};

/**
 * Only relative addresses of the API itself (`/api/...`) are accepted for the boleto PDF: anything
 * else (another host, `javascript:`) is dropped and the PDF is fetched by `orderId`.
 */
const toApiPath = (value: unknown): string | null =>
  (typeof value === 'string' && /^\/api\/[\w\-./]+$/.test(value) ? value : null);

export const toPaymentCheckout = (value: unknown): PaymentCheckout | null => {
  if (!isObject(value)) return null;
  const raw = isObject(value.payment) ? value.payment : value;
  const orderId = toNumberOrNull(raw.orderId);
  if (orderId === null) return null;
  const pix = isObject(raw.pix) && typeof raw.pix.copyPaste === 'string'
    ? {
      qrCodeImage: typeof raw.pix.qrCodeImage === 'string' && raw.pix.qrCodeImage.startsWith('data:image/')
        ? raw.pix.qrCodeImage : '',
      copyPaste: raw.pix.copyPaste,
      expiresAt: toStringOrNull(raw.pix.expiresAt),
    }
    : null;
  const boleto = isObject(raw.boleto) && typeof raw.boleto.digitableLine === 'string'
    ? { digitableLine: raw.boleto.digitableLine, pdfUrl: toApiPath(raw.boleto.pdfUrl) }
    : null;
  const kind = toOrderKind(raw.kind);
  const status = toOrderStatus(raw.status);
  const method = toPaymentMethod(raw.method);
  return {
    orderId,
    kind,
    upcoming: raw.upcoming === true,
    canCancel: toCanCancel(raw.canCancel, status, kind, method),
    status,
    method,
    amount: toNumberOrNull(raw.amount) ?? 0,
    listAmount: toNumberOrNull(raw.listAmount) ?? 0,
    prorationCredit: toNumberOrNull(raw.prorationCredit) ?? 0,
    dueDate: toStringOrNull(raw.dueDate),
    pix,
    boleto,
    card: isObject(raw.card) ? toSavedCard(raw.card) : null,
    message: toStringOrNull(raw.message),
    cardSaved: typeof raw.cardSaved === 'boolean' ? raw.cardSaved : null,
    cardSavedMessage: toStringOrNull(raw.cardSavedMessage),
  };
};

/**
 * Billing refusal (`BillingErrorResult`): an ApiError (same `status`/`code`/`message`) plus the
 * order of a `payment_refused`/`payment_pending`, the `pendingOrderId` of a `subscription_pending`
 * and the `requiresPayment`/`planKey` of a `payment_required`.
 */
export class BillingApiError extends ApiError implements BillingErrorDetails {
  readonly payment: PaymentCheckout | null;
  readonly pendingOrderId: number | null;
  readonly requiresPayment: boolean;
  readonly planKey: PlanKey | null;

  constructor(base: ApiError, details: BillingErrorDetails) {
    super(base.status, base.message, base.erros, base.code, base.retryAfterSeconds, base.network, base.planLimit);
    this.name = 'BillingApiError';
    this.payment = details.payment;
    this.pendingOrderId = details.pendingOrderId;
    this.requiresPayment = details.requiresPayment;
    this.planKey = details.planKey;
  }
}

/** Extra fields of a `BillingErrorResult` body (all null/false when absent or not JSON). */
export const toBillingErrorDetails = (text: string): BillingErrorDetails => {
  let body: unknown = null;
  try {
    body = text ? JSON.parse(text) : null;
  } catch {
    body = null;
  }
  if (!isObject(body)) return { payment: null, pendingOrderId: null, requiresPayment: false, planKey: null };
  return {
    payment: isObject(body.payment) ? toPaymentCheckout(body.payment) : null,
    pendingOrderId: toNumberOrNull(body.pendingOrderId),
    requiresPayment: body.requiresPayment === true,
    planKey: toPlanKey(body.planKey),
  };
};

/** Reads a failed billing answer once: the ApiError fields plus the `BillingErrorResult` extras. */
const readBillingError = async (response: Response): Promise<BillingApiError> => {
  let text = '';
  try {
    text = await response.text();
  } catch {
    /* no body */
  }
  const replay = {
    ok: response.ok,
    status: response.status,
    statusText: response.statusText,
    headers: response.headers,
    text: async () => text,
  } as unknown as Response;
  return new BillingApiError(await readApiError(replay), toBillingErrorDetails(text));
};

const envelope = (body: Raw):{ sucesso: boolean; mensagem: string | null; erros: string[] | null } => ({
  sucesso: body.sucesso !== false,
  mensagem: typeof body.mensagem === 'string' ? body.mensagem : null,
  erros: Array.isArray(body.erros) ? body.erros.filter((e): e is string => typeof e === 'string') : null,
});

/**
 * Billing Service — plans, subscription and payment history of the signed-in account
 * (`api/Billing`, feature 017). Failures throw an `ApiError` (with `code` / plan-limit details).
 * Card data is sent straight from the form to the API and never stored, cached or logged here.
 */
class BillingService {
  private config: BillingServiceConfig;

  constructor(config: BillingServiceConfig = { onUnauthorized: handleUnauthorized }) {
    this.config = config;
  }

  private async handleResponse(response: Response, authenticated: boolean = true): Promise<Raw> {
    if (response.status === 401 && authenticated) {
      this.config.onUnauthorized?.();
      throw await readApiError(response);
    }
    if (!response.ok) {
      const error = await readBillingError(response);
      throw authenticated ? panelError(error) : error;
    }
    if (response.status === 204) return {};
    const text = await response.text();
    if (!text) return {};
    const body: unknown = JSON.parse(text);
    return isObject(body) ? body : { value: body };
  }

  /** Plan catalog and payment availability (anonymous, `GET api/Billing/plans`). */
  async getPlans(): Promise<PlanListResult> {
    const response = await fetch(`${BILLING_BASE}/plans`, { headers: getHeaders(false) });
    const body = await this.handleResponse(response, false);
    const plans = Array.isArray(body.plans)
      ? body.plans.map(toPlanInfo).filter((plan): plan is PlanInfo => plan !== null)
      : [];
    plans.sort((a, b) => PLAN_KEYS.indexOf(a.key) - PLAN_KEYS.indexOf(b.key));
    return { ...envelope(body), plans, payments: toPayments(body.payments) };
  }

  /** Effective plan, usage and next charge of the account (`GET api/Billing/subscription`). */
  async getSubscription(): Promise<SubscriptionResult> {
    const response = await fetch(`${BILLING_BASE}/subscription`, { headers: getHeaders(true) });
    const body = await this.handleResponse(response);
    return { ...envelope(body), subscription: toSubscription(body) };
  }

  /** Preview of a plan change (`GET api/Billing/plan/preview?planKey=`). */
  async previewPlan(planKey: PlanKey): Promise<PlanPreviewResult> {
    const response = await fetch(`${BILLING_BASE}/plan/preview?planKey=${encodeURIComponent(planKey)}`, { headers: getHeaders(true) });
    const body = await this.handleResponse(response);
    return { ...envelope(body), preview: toPreview(body) };
  }

  /** Schedules a downgrade, or undoes a scheduled change/cancel with the current plan (`PUT api/Billing/plan`). */
  async changePlan(planKey: PlanKey): Promise<BillingStatusResult> {
    const response = await fetch(`${BILLING_BASE}/plan`, {
      method: 'PUT', headers: getHeaders(true), body: JSON.stringify({ planKey }),
    });
    return envelope(await this.handleResponse(response));
  }

  /** Cancels the subscription; the plan lasts until `planRenewsAt` (`DELETE api/Billing/subscription`). */
  async cancelSubscription(): Promise<BillingStatusResult> {
    const response = await fetch(`${BILLING_BASE}/subscription`, { method: 'DELETE', headers: getHeaders(true) });
    return envelope(await this.handleResponse(response));
  }

  /** Saved card summary (brand + last 4) or null (`GET api/Billing/saved-card`). */
  async getSavedCard(): Promise<SavedCardResult> {
    const response = await fetch(`${BILLING_BASE}/saved-card`, { headers: getHeaders(true) });
    const body = await this.handleResponse(response);
    return { ...envelope(body), card: toSavedCard(body) };
  }

  /** Removes the saved card (`DELETE api/Billing/saved-card`). */
  async removeSavedCard(): Promise<BillingStatusResult> {
    const response = await fetch(`${BILLING_BASE}/saved-card`, { method: 'DELETE', headers: getHeaders(true) });
    return envelope(await this.handleResponse(response));
  }

  /** Paged payment history (`GET api/Billing/orders?skip&take`). */
  async listOrders(skip: number = 0, take: number = 20): Promise<BillingOrderListResult> {
    const response = await fetch(`${BILLING_BASE}/orders?skip=${skip}&take=${take}`, { headers: getHeaders(true) });
    const body = await this.handleResponse(response);
    const items = Array.isArray(body.items)
      ? body.items.map(toOrder).filter((order): order is BillingOrder => order !== null)
      : [];
    return { ...envelope(body), items, hasMore: body.hasMore === true };
  }

  /** Cancels a pending order (`POST api/Billing/orders/{orderId}/cancel`). */
  async cancelOrder(orderId: number): Promise<BillingStatusResult> {
    const response = await fetch(`${BILLING_BASE}/orders/${orderId}/cancel`, { method: 'POST', headers: getHeaders(true) });
    return envelope(await this.handleResponse(response));
  }

  /** Payer data of the owner, CPF/CNPJ masked (`GET api/Billing/profile`); null before the first payment. */
  async getProfile(): Promise<BillingProfileResult> {
    const response = await fetch(`${BILLING_BASE}/profile`, { headers: getHeaders(true) });
    const body = await this.handleResponse(response);
    return { ...envelope(body), profile: toProfile(body) };
  }

  /** Saves the payer data (`PUT api/Billing/profile`); a new CPF/CNPJ removes the saved card. */
  async updateProfile(profile: BillingProfile): Promise<BillingProfileResult> {
    const response = await fetch(`${BILLING_BASE}/profile`, {
      method: 'PUT', headers: getHeaders(true), body: JSON.stringify({ name: profile.name, cpfCnpj: profile.cpfCnpj }),
    });
    const body = await this.handleResponse(response);
    return { ...envelope(body), profile: toProfile(body) };
  }

  /**
   * Subscribes to a plan or upgrades (`POST api/Billing/subscription` → 201 `PaymentCheckoutInfo`).
   * The card data goes in this single request and is never kept, cached nor logged here.
   */
  async subscribe(planKey: PlanKey, payment: PaymentRequest): Promise<PaymentCheckoutResult> {
    const response = await fetch(`${BILLING_BASE}/subscription`, {
      method: 'POST', headers: getHeaders(true), body: JSON.stringify({ planKey, payment }),
    });
    const body = await this.handleResponse(response);
    return { ...envelope(body), payment: toPaymentCheckout(body) };
  }

  /** Replaces the card of the next charges (`PUT api/Billing/subscription/card`); same transport rules. */
  async updateSubscriptionCard(
    creditCard: CreditCardInput,
    creditCardHolder: CardHolderInput,
    saveCard: boolean = false,
  ): Promise<SavedCardResult> {
    const response = await fetch(`${BILLING_BASE}/subscription/card`, {
      method: 'PUT', headers: getHeaders(true), body: JSON.stringify({ creditCard, creditCardHolder, saveCard }),
    });
    const body = await this.handleResponse(response);
    return {
      ...envelope(body),
      card: toSavedCard(body),
      cardSaved: typeof body.cardSaved === 'boolean' ? body.cardSaved : null,
      cardSavedMessage: toStringOrNull(body.cardSavedMessage),
    };
  }

  /** Current status of an order + PIX/boleto data, for the polling (`GET api/Billing/orders/{id}/payment`). */
  async getOrderPayment(orderId: number): Promise<PaymentCheckoutResult> {
    const response = await fetch(`${BILLING_BASE}/orders/${orderId}/payment`, { headers: getHeaders(true) });
    const body = await this.handleResponse(response);
    return { ...envelope(body), payment: toPaymentCheckout(body) };
  }

  /** Boleto PDF served by the API itself with the user token (`GET api/Billing/orders/{id}/boleto.pdf`). */
  async downloadBoleto(orderId: number): Promise<Blob> {
    const response = await fetch(`${BILLING_BASE}/orders/${orderId}/boleto.pdf`, { headers: getHeaders(true, false) });
    if (response.status === 401) {
      this.config.onUnauthorized?.();
      throw await readApiError(response);
    }
    if (!response.ok) throw panelError(await readApiError(response));
    return response.blob();
  }
}

export const billingService = new BillingService();
export default BillingService;
