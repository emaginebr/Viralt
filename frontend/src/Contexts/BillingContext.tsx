import { createContext, useCallback, useEffect, useRef, useState, type PropsWithChildren } from 'react';
import { billingService } from '../Services/billingService';
import { PLAN_LIMIT_EVENT } from '../Services/apiHelpers';
import { useAuth } from '../hooks/useAuth';
import {
  FALLBACK_PAYMENTS,
  FALLBACK_PLANS,
  type BillingOrderListResult,
  type BillingProfile,
  type BillingProfileResult,
  type BillingStatusResult,
  type CardHolderInput,
  type CreditCardInput,
  type PaymentCheckoutResult,
  type PaymentRequest,
  type PaymentsInfo,
  type PlanInfo,
  type PlanKey,
  type PlanListResult,
  type PlanPreviewResult,
  type SavedCardResult,
  type SubscriptionInfo,
  type SubscriptionResult,
} from '../types/billing';

/** Load state of the plan catalog / the subscription. */
export type BillingLoadState = 'idle' | 'loading' | 'ready' | 'failed';

interface BillingContextType {
  // State
  /** Plan catalog (`GET api/Billing/plans`); the static fallback until (or if) the API answers. */
  plans: PlanInfo[];
  /** Payment availability of the catalog. */
  payments: PaymentsInfo;
  plansState: BillingLoadState;
  /** True when `plans` comes from the static fallback (API failed or not loaded yet). */
  plansFromFallback: boolean;
  /** Subscription of the signed-in account; null when signed out or unknown. */
  subscription: SubscriptionInfo | null;
  subscriptionState: BillingLoadState;
  /**
   * Effective plan of the signed-in account; null = unknown (signed out, e-mail not confirmed,
   * `GET api/Billing/subscription` not available or failed).
   */
  currentPlanKey: PlanKey | null;
  loading: boolean;
  error: string | null;
  // API Methods
  getPlans: () => Promise<PlanListResult>;
  getSubscription: () => Promise<SubscriptionResult>;
  previewPlan: (planKey: PlanKey) => Promise<PlanPreviewResult>;
  changePlan: (planKey: PlanKey) => Promise<BillingStatusResult>;
  cancelSubscription: () => Promise<BillingStatusResult>;
  getSavedCard: () => Promise<SavedCardResult>;
  removeSavedCard: () => Promise<BillingStatusResult>;
  listOrders: (skip?: number, take?: number) => Promise<BillingOrderListResult>;
  cancelOrder: (orderId: number) => Promise<BillingStatusResult>;
  getProfile: () => Promise<BillingProfileResult>;
  updateProfile: (profile: BillingProfile) => Promise<BillingProfileResult>;
  /**
   * Subscribes / upgrades. The card data is only forwarded to the service (never kept in this
   * context); the subscription is refreshed when the answer is already `paid`.
   */
  subscribe: (planKey: PlanKey, payment: PaymentRequest) => Promise<PaymentCheckoutResult>;
  updateSubscriptionCard: (creditCard: CreditCardInput, holder: CardHolderInput, saveCard?: boolean) => Promise<SavedCardResult>;
  getOrderPayment: (orderId: number) => Promise<PaymentCheckoutResult>;
  downloadBoleto: (orderId: number) => Promise<Blob>;
  // State Management
  /** Loads the catalog once (keeps the static fallback on failure). */
  loadPlans: (force?: boolean) => Promise<void>;
  /** Loads the subscription of the signed-in account (failure = plan unknown, never throws). */
  loadSubscription: () => Promise<void>;
  clearError: () => void;
}

const BillingContext = createContext<BillingContextType | undefined>(undefined);

const message = (err: unknown): string => (err instanceof Error ? err.message : 'Unknown error');

/**
 * Plans and subscription of the account (feature 017). The catalog is public; the subscription is
 * loaded for a signed-in account with a confirmed e-mail and refreshed after a 403
 * `PLAN_LIMIT_REACHED` (usage changed). Checkout methods only forward the card data to the service:
 * no card field is ever kept in this context.
 */
export const BillingProvider = ({ children }: PropsWithChildren) => {
  const { isAuthenticated, emailConfirmed, user } = useAuth();
  const [plans, setPlans] = useState<PlanInfo[]>([...FALLBACK_PLANS]);
  const [payments, setPayments] = useState<PaymentsInfo>(FALLBACK_PAYMENTS);
  const [plansState, setPlansState] = useState<BillingLoadState>('idle');
  const [subscription, setSubscription] = useState<SubscriptionInfo | null>(null);
  const [subscriptionState, setSubscriptionState] = useState<BillingLoadState>('idle');
  const [loading, setLoading] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);
  const plansRequest = useRef<Promise<void> | null>(null);
  const userId = user?.userId ?? null;
  const canLoadSubscription = isAuthenticated && emailConfirmed;

  const handleError = (err: unknown): never => {
    setError(message(err));
    throw err;
  };

  // --- API Methods ---

  const getPlans = useCallback(async (): Promise<PlanListResult> => {
    try { setError(null); return await billingService.getPlans(); }
    catch (err) { return handleError(err); }
  }, []);

  const getSubscription = useCallback(async (): Promise<SubscriptionResult> => {
    try { setError(null); return await billingService.getSubscription(); }
    catch (err) { return handleError(err); }
  }, []);

  const previewPlan = useCallback(async (planKey: PlanKey): Promise<PlanPreviewResult> => {
    try { setError(null); return await billingService.previewPlan(planKey); }
    catch (err) { return handleError(err); }
  }, []);

  const changePlan = useCallback(async (planKey: PlanKey): Promise<BillingStatusResult> => {
    try { setError(null); return await billingService.changePlan(planKey); }
    catch (err) { return handleError(err); }
  }, []);

  const cancelSubscription = useCallback(async (): Promise<BillingStatusResult> => {
    try { setError(null); return await billingService.cancelSubscription(); }
    catch (err) { return handleError(err); }
  }, []);

  const getSavedCard = useCallback(async (): Promise<SavedCardResult> => {
    try { setError(null); return await billingService.getSavedCard(); }
    catch (err) { return handleError(err); }
  }, []);

  const removeSavedCard = useCallback(async (): Promise<BillingStatusResult> => {
    try { setError(null); return await billingService.removeSavedCard(); }
    catch (err) { return handleError(err); }
  }, []);

  const listOrders = useCallback(async (skip: number = 0, take: number = 20): Promise<BillingOrderListResult> => {
    try { setError(null); return await billingService.listOrders(skip, take); }
    catch (err) { return handleError(err); }
  }, []);

  // --- Checkout and payments (card data is only forwarded, never stored here) ---

  const cancelOrder = useCallback(async (orderId: number): Promise<BillingStatusResult> => {
    try { setError(null); return await billingService.cancelOrder(orderId); }
    catch (err) { return handleError(err); }
  }, []);

  const getProfile = useCallback(async (): Promise<BillingProfileResult> => {
    try { setError(null); return await billingService.getProfile(); }
    catch (err) { return handleError(err); }
  }, []);

  const updateProfile = useCallback(async (profile: BillingProfile): Promise<BillingProfileResult> => {
    try { setError(null); return await billingService.updateProfile(profile); }
    catch (err) { return handleError(err); }
  }, []);

  const updateSubscriptionCard = useCallback(
    async (creditCard: CreditCardInput, holder: CardHolderInput, saveCard: boolean = false): Promise<SavedCardResult> => {
      try { setError(null); return await billingService.updateSubscriptionCard(creditCard, holder, saveCard); }
      catch (err) { return handleError(err); }
    },
    [],
  );

  const getOrderPayment = useCallback(async (orderId: number): Promise<PaymentCheckoutResult> => {
    // Polling: no shared `error` state (each tick is handled by the caller).
    return billingService.getOrderPayment(orderId);
  }, []);

  const downloadBoleto = useCallback(async (orderId: number): Promise<Blob> => {
    try { setError(null); return await billingService.downloadBoleto(orderId); }
    catch (err) { return handleError(err); }
  }, []);

  const loadPlans = useCallback(async (force: boolean = false): Promise<void> => {
    if (plansRequest.current && !force) return plansRequest.current;
    const request = (async () => {
      setPlansState('loading');
      setLoading(true);
      try {
        const result = await billingService.getPlans();
        if (!result.sucesso || result.plans.length === 0) throw new Error(result.mensagem || 'Failed to load plans');
        setPlans(result.plans);
        setPayments(result.payments);
        setPlansState('ready');
      } catch (err) {
        // The home never breaks: the static catalog stays.
        setError(message(err));
        setPlansState('failed');
      } finally {
        setLoading(false);
      }
    })();
    plansRequest.current = request;
    return request;
  }, []);

  const loadSubscription = useCallback(async (): Promise<void> => {
    if (!canLoadSubscription) {
      setSubscription(null);
      setSubscriptionState('idle');
      return;
    }
    setSubscriptionState('loading');
    try {
      const result = await billingService.getSubscription();
      if (!result.sucesso || !result.subscription) throw new Error(result.mensagem || 'Failed to load subscription');
      setSubscription(result.subscription);
      setSubscriptionState('ready');
    } catch {
      // The endpoint may not exist yet: the plan is "unknown".
      setSubscription(null);
      setSubscriptionState('failed');
    }
  }, [canLoadSubscription]);

  const subscribe = useCallback(async (planKey: PlanKey, payment: PaymentRequest): Promise<PaymentCheckoutResult> => {
    setLoading(true);
    try {
      setError(null);
      const result = await billingService.subscribe(planKey, payment);
      if (result.payment?.status === 'paid') void loadSubscription();
      return result;
    } catch (err) {
      return handleError(err);
    } finally {
      setLoading(false);
    }
  }, [loadSubscription]);

  const clearError = useCallback(() => { setError(null); }, []);

  // Subscription follows the session (sign in/out, other account, e-mail confirmed).
  useEffect(() => {
    void loadSubscription();
  }, [loadSubscription, userId]);

  // A plan-limit refusal means the usage changed: refresh the subscription (counters).
  useEffect(() => {
    const onPlanLimit = (): void => { void loadSubscription(); };
    window.addEventListener(PLAN_LIMIT_EVENT, onPlanLimit);
    return () => window.removeEventListener(PLAN_LIMIT_EVENT, onPlanLimit);
  }, [loadSubscription]);

  const value: BillingContextType = {
    plans,
    payments,
    plansState,
    plansFromFallback: plansState !== 'ready',
    subscription,
    subscriptionState,
    currentPlanKey: subscription?.planKey ?? null,
    loading,
    error,
    getPlans, getSubscription, previewPlan, changePlan, cancelSubscription, getSavedCard, removeSavedCard, listOrders,
    cancelOrder, getProfile, updateProfile, subscribe, updateSubscriptionCard, getOrderPayment, downloadBoleto,
    loadPlans, loadSubscription, clearError,
  };

  return <BillingContext.Provider value={value}>{children}</BillingContext.Provider>;
};

export default BillingContext;
