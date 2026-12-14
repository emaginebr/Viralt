import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import type {
  BillingProfile,
  PaymentCheckout,
  PaymentMethod,
  PlanInfo,
  PlanKey,
  PlanPreviewInfo,
  SavedCardInfo,
} from '../../types/billing';
import { useBilling } from '../../hooks/useBilling';
import { planRank } from '../../Components/billing/planFormat';
import {
  parseWizardParams,
  resolveStep,
  sameParams,
  wizardSearch,
  type WizardParams,
  type WizardResolution,
  type WizardStep,
} from './wizardState';

export type WizardLoadState = 'loading' | 'ready' | 'failed';

const DEFAULT_METHODS: PaymentMethod[] = ['pix', 'boleto', 'credit_card'];

export interface CheckoutWizard {
  loadState: WizardLoadState;
  reload: () => void;
  /** Resolved state (after the `resolveStep` guard). */
  params: WizardParams;
  resolution: WizardResolution | null;
  planKey: PlanKey | null;
  plan: PlanInfo | null;
  preview: PlanPreviewInfo | null;
  profile: BillingProfile | null;
  savedCard: SavedCardInfo | null;
  /** Order of `order` (or the one just created by "Gerar"/"Pagar"). */
  order: PaymentCheckout | null;
  methods: PaymentMethod[];
  paymentsEnabled: boolean;
  /** Moves forward/back to a step (history push). */
  go: (step: WizardStep, patch?: Partial<WizardParams>) => void;
  /** Corrects the URL without a new history entry (replace). */
  replace: (patch: Partial<WizardParams>) => void;
  setProfile: (profile: BillingProfile | null) => void;
  refreshSavedCard: () => Promise<void>;
  /** Keeps the order created at the payment step (the URL gets `order={id}` via `replace`). */
  setOrder: (order: PaymentCheckout | null) => void;
}

/**
 * State of the checkout wizard (feature 018, research R1/R2): `plan`, `step`, `method` and `order`
 * live in the query string; the data comes from the server on every load (preview, payer profile,
 * saved card, order). Card data never goes through this hook — it stays in `CreditCardForm`.
 */
export const useCheckoutWizard = (): CheckoutWizard => {
  const [searchParams, setSearchParams] = useSearchParams();
  const requested = useMemo(() => parseWizardParams(searchParams), [searchParams]);
  const {
    plans, payments, loadPlans, currentPlanKey, previewPlan, getProfile, getSavedCard, getOrderPayment, listOrders,
  } = useBilling();

  const [reloadKey, setReloadKey] = useState(0);
  const [baseState, setBaseState] = useState<WizardLoadState>('loading');
  const [profile, setProfile] = useState<BillingProfile | null>(null);
  const [savedCard, setSavedCard] = useState<SavedCardInfo | null>(null);
  const [preview, setPreview] = useState<{ plan: PlanKey; info: PlanPreviewInfo | null } | null>(null);
  const [order, setOrderState] = useState<PaymentCheckout | null>(null);
  const [orderLookup, setOrderLookup] = useState<{ id: number; plan: PlanKey | null; done: boolean } | null>(null);
  const orderRef = useRef<PaymentCheckout | null>(null);

  const setOrder = useCallback((next: PaymentCheckout | null) => {
    orderRef.current = next;
    setOrderState(next);
  }, []);

  const refreshSavedCard = useCallback(async (): Promise<void> => {
    try {
      const result = await getSavedCard();
      setSavedCard(result.card ?? null);
    } catch {
      setSavedCard(null);
    }
  }, [getSavedCard]);

  // Base data: catalog, payer profile and saved card.
  useEffect(() => {
    let active = true;
    setBaseState('loading');
    void loadPlans();
    getProfile()
      .then(async (result) => {
        if (!active) return;
        setProfile(result.profile ?? null);
        await refreshSavedCard();
        if (active) setBaseState('ready');
      })
      .catch(() => { if (active) setBaseState('failed'); });
    return () => { active = false; };
  }, [loadPlans, getProfile, refreshSavedCard, reloadKey]);

  // The order of `order` (skipped when it is the one just created here).
  useEffect(() => {
    const id = requested.order;
    if (id === null) { setOrderLookup(null); return; }
    if (orderRef.current?.orderId === id) {
      setOrderLookup((current) => (current?.id === id ? current : { id, plan: requested.plan, done: true }));
      return;
    }
    let active = true;
    setOrderLookup({ id, plan: requested.plan, done: false });
    const load = async (): Promise<void> => {
      let payment: PaymentCheckout | null = null;
      try { payment = (await getOrderPayment(id)).payment ?? null; } catch { payment = null; }
      let plan: PlanKey | null = requested.plan;
      if (!plan && payment) {
        try {
          const list = await listOrders(0, 50);
          plan = list.items.find((item) => item.orderId === id)?.planKey ?? null;
        } catch { plan = null; }
      }
      if (!active) return;
      orderRef.current = payment;
      setOrderState(payment);
      setOrderLookup({ id, plan, done: true });
    };
    void load();
    return () => { active = false; };
  }, [requested.order, requested.plan, getOrderPayment, listOrders, reloadKey]);

  const planKey: PlanKey | null = requested.plan ?? (orderLookup?.id === requested.order ? orderLookup?.plan ?? null : null);

  // Preview of the plan change (kind + amounts of the summary).
  useEffect(() => {
    if (!planKey || planKey === 'free') return;
    let active = true;
    previewPlan(planKey)
      .then((result) => { if (active) setPreview({ plan: planKey, info: result.preview ?? null }); })
      .catch(() => { if (active) setPreview({ plan: planKey, info: null }); });
    return () => { active = false; };
  }, [planKey, previewPlan, reloadKey]);

  const previewInfo = preview && preview.plan === planKey ? preview.info : null;
  const previewReady = !planKey || planKey === 'free' || (preview !== null && preview.plan === planKey);
  // An order created here is ready at once (no skeleton flash between "Gerar" and the QR/slip).
  const orderReady = requested.order === null
    || (order !== null && order.orderId === requested.order && planKey !== null)
    || (orderLookup !== null && orderLookup.id === requested.order && orderLookup.done);
  const loadState: WizardLoadState = baseState === 'failed'
    ? 'failed'
    : baseState === 'ready' && orderReady && previewReady ? 'ready' : 'loading';

  const methods = payments.methods.length > 0 ? payments.methods : DEFAULT_METHODS;
  const changeKind = previewInfo?.changeKind
    ?? (planKey && currentPlanKey
      ? (planKey === currentPlanKey ? 'same' : planRank(planKey) > planRank(currentPlanKey) ? 'upgrade' : 'downgrade')
      : null);

  const resolution = useMemo<WizardResolution | null>(() => {
    if (loadState !== 'ready') return null;
    const currentOrder = requested.order !== null && order?.orderId === requested.order ? order : null;
    return resolveStep(requested, {
      plan: planKey,
      changeKind,
      hasProfile: Boolean(profile),
      hasSavedCard: Boolean(savedCard),
      methods,
      order: currentOrder ? { status: currentOrder.status, method: currentOrder.method } : null,
    });
  }, [loadState, requested, order, planKey, changeKind, profile, savedCard, methods]);

  const params: WizardParams = resolution?.kind === 'step' ? resolution.params : requested;

  // The guard corrects the URL with `replace` (never a new history entry).
  useEffect(() => {
    if (resolution?.kind !== 'step') return;
    if (!sameParams(resolution.params, requested)) {
      setSearchParams(wizardSearch(resolution.params), { replace: true });
    }
  }, [resolution, requested, setSearchParams]);

  const go = useCallback((step: WizardStep, patch: Partial<WizardParams> = {}) => {
    setSearchParams(wizardSearch({ ...params, ...patch, step }));
  }, [params, setSearchParams]);

  const replace = useCallback((patch: Partial<WizardParams>) => {
    setSearchParams(wizardSearch({ ...params, ...patch }), { replace: true });
  }, [params, setSearchParams]);

  const reload = useCallback(() => setReloadKey((key) => key + 1), []);

  const plan = planKey ? plans.find((item) => item.key === planKey) ?? null : null;

  return {
    loadState,
    reload,
    params,
    resolution,
    planKey,
    plan,
    preview: previewInfo,
    profile,
    savedCard,
    order,
    methods,
    paymentsEnabled: payments.enabled,
    go,
    replace,
    setProfile,
    refreshSavedCard,
    setOrder,
  };
};

export default useCheckoutWizard;
