import {
  PLAN_KEYS,
  type OrderPaymentStatus,
  type PaymentMethod,
  type PlanChangeKind,
  type PlanKey,
} from '../../types/billing';

/**
 * Wizard state of `/account/plan/checkout` (feature 018, research R1/R2, data-model "Estado do
 * wizard"): everything lives in the query string (`plan`, `step`, `method`, `order`). Card data is
 * never part of it.
 */
export type WizardStep = 'plan' | 'payer' | 'method' | 'payment' | 'done';

/** Choice of the `method` step (`saved_card` = the card saved with consent). */
export type WizardMethod = 'saved_card' | 'credit_card' | 'pix' | 'boleto';

export const WIZARD_STEPS: readonly WizardStep[] = ['plan', 'payer', 'method', 'payment', 'done'];
export const WIZARD_METHODS: readonly WizardMethod[] = ['saved_card', 'credit_card', 'pix', 'boleto'];

export const PLAN_CHANGE_URL = '/account/plan/change';
export const ACCOUNT_PLAN_PATH = '/account/plan';

export interface WizardParams {
  plan: PlanKey | null;
  step: WizardStep | null;
  method: WizardMethod | null;
  order: number | null;
}

export const stepIndex = (step: WizardStep): number => WIZARD_STEPS.indexOf(step);

const toPlan = (value: string | null): PlanKey | null =>
  (value && (PLAN_KEYS as readonly string[]).includes(value) ? (value as PlanKey) : null);
const toStep = (value: string | null): WizardStep | null =>
  (value && (WIZARD_STEPS as readonly string[]).includes(value) ? (value as WizardStep) : null);
const toMethod = (value: string | null): WizardMethod | null =>
  (value && (WIZARD_METHODS as readonly string[]).includes(value) ? (value as WizardMethod) : null);
const toOrder = (value: string | null): number | null => {
  if (!value || !/^\d{1,15}$/.test(value)) return null;
  const id = Number(value);
  return id > 0 ? id : null;
};

/** Reads the wizard params; unknown values become null (the guard decides what to do). */
export const parseWizardParams = (searchParams: URLSearchParams): WizardParams => ({
  plan: toPlan(searchParams.get('plan')),
  step: toStep(searchParams.get('step')),
  method: toMethod(searchParams.get('method')),
  order: toOrder(searchParams.get('order')),
});

/** Query string of a wizard state (only the params that are set, in a stable order). */
export const wizardSearch = (params: WizardParams): string => {
  const next = new URLSearchParams();
  if (params.plan) next.set('plan', params.plan);
  if (params.step) next.set('step', params.step);
  if (params.method) next.set('method', params.method);
  if (params.order !== null) next.set('order', String(params.order));
  return next.toString();
};

export const sameParams = (a: WizardParams, b: WizardParams): boolean =>
  a.plan === b.plan && a.step === b.step && a.method === b.method && a.order === b.order;

/** Method of an existing order as a wizard method. */
export const methodOfOrder = (method: PaymentMethod | null): WizardMethod | null => method;

/** The payment method sent to the API for a wizard method. */
export const apiMethodOf = (method: WizardMethod): PaymentMethod => (method === 'saved_card' ? 'credit_card' : method);

export interface WizardContext {
  /** Plan of the wizard: from `plan` or, with `order` only, from the order. */
  plan: PlanKey | null;
  /** Kind of change from the preview (`same` = already on this plan); null when unknown. */
  changeKind: PlanChangeKind | null;
  /** The owner has payer data (name + CPF/CNPJ). */
  hasProfile: boolean;
  hasSavedCard: boolean;
  /** Methods offered by the API (`payments.methods`). */
  methods: readonly PaymentMethod[];
  /** The order of `order`, once loaded; null when absent or not found. */
  order: { status: OrderPaymentStatus; method: PaymentMethod | null } | null;
}

export type WizardResolution =
  | { kind: 'step'; params: WizardParams }
  | { kind: 'redirect'; to: string };

const isMethodAvailable = (method: WizardMethod, context: WizardContext): boolean =>
  method === 'saved_card'
    ? context.hasSavedCard && context.methods.includes('credit_card')
    : context.methods.includes(method);

/** Statuses of an order that keep the wizard on `payment` (waiting or showing the final message). */
const STAYS_ON_PAYMENT: readonly OrderPaymentStatus[] = ['pending', 'review', 'refunded'];

/**
 * Guard of the wizard (research R2): the requested step only holds when the previous ones are
 * satisfied; otherwise the first pending step. Pure, so it is tested without the UI. A paid order
 * always means `done`; an expired, canceled or refused order goes back to `method` without `order`.
 * `payment` without an order is valid: that is where "Gerar PIX/boleto" or "Pagar" creates the charge.
 */
export const resolveStep = (requested: WizardParams, context: WizardContext): WizardResolution => {
  const plan = requested.plan ?? context.plan;

  if (requested.order !== null && context.order) {
    const { status } = context.order;
    if (status === 'paid') return { kind: 'step', params: { plan, step: 'done', method: requested.method, order: requested.order } };
    if (STAYS_ON_PAYMENT.includes(status)) {
      return {
        kind: 'step',
        params: { plan, step: 'payment', method: requested.method ?? methodOfOrder(context.order.method), order: requested.order },
      };
    }
    // Expired, canceled, refused, not charged: choose the method again, without the old order.
    if (!plan || plan === 'free') return { kind: 'redirect', to: PLAN_CHANGE_URL };
    return { kind: 'step', params: { plan, step: 'method', method: requested.method, order: null } };
  }

  if (!plan || plan === 'free') return { kind: 'redirect', to: PLAN_CHANGE_URL };
  if (context.changeKind === 'same') return { kind: 'redirect', to: ACCOUNT_PLAN_PATH };
  if (context.changeKind === 'downgrade') return { kind: 'redirect', to: `${PLAN_CHANGE_URL}?plan=${plan}&step=confirm` };

  const method = requested.method && isMethodAvailable(requested.method, context) ? requested.method : null;
  // `done` without a paid order is not a real step: fall back to the first pending one.
  let step: WizardStep = requested.step === 'done' ? 'payment' : requested.step ?? 'plan';

  if (stepIndex(step) >= stepIndex('method') && !context.hasProfile) step = 'payer';
  if (stepIndex(step) >= stepIndex('payment') && !method) step = 'method';

  return { kind: 'step', params: { plan, step, method, order: null } };
};
