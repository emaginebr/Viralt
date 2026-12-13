import type { TFunction } from 'i18next';
import { PLAN_KEYS, type PlanInfo, type PlanKey } from '../../types/billing';

const BRL = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' });

/** Money in BRL in every language (docs/design/pricing.md §1.3); "R$ 0" for the free plan. */
export const formatBrl = (value: number): string =>
  (value === 0 ? 'R$ 0' : BRL.format(value).replace(/ /g, ' '));

/** Display name of a plan: the translated name, else the catalog name, else the key. */
export const planName = (t: TFunction, key: PlanKey | null | undefined, fallback?: string): string => {
  if (!key) return fallback ?? '';
  const translated = t(`plans.name.${key}`, { defaultValue: '' });
  return translated || fallback || key;
};

/** Position of a plan in the fixed order Free < Basic < Business < Enterprise. */
export const planRank = (key: PlanKey): number => PLAN_KEYS.indexOf(key);

/** State of a plan card for the viewer (docs/design/pricing.md §2.4). */
export type PlanCardState = 'visitor' | 'current' | 'upgrade' | 'downgrade' | 'unavailable';

/**
 * Card state: visitor when signed out or when the plan of the account is unknown; paid plans
 * become `unavailable` when payments are off (except the current plan).
 */
export const planCardState = (
  plan: PlanInfo,
  signedIn: boolean,
  currentPlanKey: PlanKey | null,
  paymentsEnabled: boolean,
): PlanCardState => {
  // Signed in with an unknown plan: treated as Free (docs §2.4: member without own plan = Free).
  const current = currentPlanKey ?? 'free';
  if (signedIn && current === plan.key) return 'current';
  if (plan.key !== 'free' && !paymentsEnabled) return 'unavailable';
  if (!signedIn) return 'visitor';
  return planRank(plan.key) > planRank(current) ? 'upgrade' : 'downgrade';
};

/** Internal URL of the checkout of a plan. */
export const checkoutUrl = (key: PlanKey): string => `/account/plan/checkout?plan=${key}`;

/** Sign-up URL that comes back to the checkout of a plan. */
export const signUpForPlanUrl = (key: PlanKey): string =>
  `/account/new-account?returnUrl=${encodeURIComponent(checkoutUrl(key))}`;
