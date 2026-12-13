import { useEffect } from 'react';
import { useLocation } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { SkeletonCard } from '../../Components/ui';
import { PlanCard } from '../../Components/billing/PlanCard';
import { planCardState } from '../../Components/billing/planFormat';
import { useAuth } from '../../hooks/useAuth';
import { useBilling } from '../../hooks/useBilling';

/** Anchor of the pricing table (`/#planos`). */
export const PRICING_SECTION_ID = 'planos';

/**
 * Pricing table of the home (`#planos`, feature 017, docs/design/pricing.md §2). Data from
 * `GET api/Billing/plans`; when the API fails the static catalog (FALLBACK_PLANS) is shown, so the
 * home never breaks. The plan of a signed-in account comes from `GET api/Billing/subscription`;
 * when unknown the cards behave as for a Free account.
 */
const PricingSection = () => {
  const { t } = useTranslation();
  const location = useLocation();
  const { isAuthenticated } = useAuth();
  const { plans, payments, plansState, currentPlanKey, loadPlans } = useBilling();

  useEffect(() => {
    void loadPlans();
  }, [loadPlans]);

  // "Planos" links point to `/#planos`: the router does not scroll to hashes by itself.
  useEffect(() => {
    if (location.hash !== `#${PRICING_SECTION_ID}`) return;
    const timer = window.setTimeout(() => {
      const section = document.getElementById(PRICING_SECTION_ID);
      if (section && typeof section.scrollIntoView === 'function') {
        const reduce = typeof window.matchMedia === 'function' && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
        section.scrollIntoView({ behavior: reduce ? 'auto' : 'smooth', block: 'start' });
      }
    }, 0);
    return () => window.clearTimeout(timer);
  }, [location.hash, location.key]);

  const loading = plansState === 'idle' || plansState === 'loading';

  return (
    <section id={PRICING_SECTION_ID} aria-labelledby="plans-title" className="scroll-mt-20 border-t border-border">
      <div className="mx-auto w-full max-w-6xl px-4 py-16 sm:px-6 lg:px-8">
        <h2 id="plans-title" className="font-display text-3xl font-bold">{t('plans.title')}</h2>
        <p className="mt-2 max-w-prose text-lg text-muted-foreground">{t('plans.subtitle')}</p>
        {loading ? (
          <ul role="list" aria-busy="true" aria-label={t('plans.loading')} className="mt-10 grid gap-6 md:grid-cols-2 lg:grid-cols-4">
            {[0, 1, 2, 3].map((i) => <li key={i}><SkeletonCard className="h-full" /></li>)}
          </ul>
        ) : (
          <ul role="list" className="mt-10 grid gap-6 md:grid-cols-2 lg:grid-cols-4">
            {plans.map((plan) => (
              <li key={plan.key}>
                <PlanCard plan={plan} state={planCardState(plan, isAuthenticated, currentPlanKey, payments.enabled)} />
              </li>
            ))}
          </ul>
        )}
        <p className="mt-6 text-sm text-muted-foreground">{t('plans.note')}</p>
      </div>
    </section>
  );
};

export default PricingSection;
