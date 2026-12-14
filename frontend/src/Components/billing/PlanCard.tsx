import { useId } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faCircleCheck } from '@fortawesome/free-solid-svg-icons';
import type { PlanInfo } from '../../types/billing';
import { Badge, Button, cn } from '../ui';
import { PlanFeatureList } from './PlanFeatureList';
import { checkoutUrl, formatBrl, planName, signUpForPlanUrl, type PlanCardState } from './planFormat';

export interface PlanCardProps {
  plan: PlanInfo;
  /** Computed by the section (docs/design/pricing.md §2.4). */
  state: PlanCardState;
  className?: string;
}

/** Action of the card by state (§2.4). */
const PlanAction = ({ plan, state }: { plan: PlanInfo; state: PlanCardState }) => {
  const { t } = useTranslation();
  const hintId = useId();
  const name = planName(t, plan.key, plan.name);
  const variant = plan.highlight ? 'primary' : 'outline';

  if (state === 'current') {
    return (
      <div
        className="flex min-h-11 items-center justify-center gap-2 rounded-md bg-surface-2 font-semibold"
        data-testid={`plan-current-${plan.key}`}
      >
        <FontAwesomeIcon icon={faCircleCheck} className="text-success" aria-hidden="true" />
        {t('plans.currentPlan')}
      </div>
    );
  }

  if (plan.key === 'free') {
    if (state === 'visitor' || state === 'unavailable') {
      return (
        <Button asChild variant="outline" size="lg" fullWidth>
          <Link to="/account/new-account">{t('plans.cta.startFree')}</Link>
        </Button>
      );
    }
    // Signed in on a paid plan: going back to Free is a cancel in "Plano e pagamentos".
    return <p className="text-center text-sm text-muted-foreground">{t('plans.cta.downgradeFreeHint')}</p>;
  }

  if (state === 'unavailable') {
    return (
      <>
        <Button variant={variant} size="lg" fullWidth disabled aria-describedby={hintId}>
          {t('plans.cta.subscribe', { plan: name })}
        </Button>
        <p id={hintId} className="mt-2 text-center text-sm text-muted-foreground">{t('plans.paymentsUnavailable')}</p>
      </>
    );
  }

  if (state === 'visitor') {
    return (
      <Button asChild variant={variant} size="lg" fullWidth>
        <Link to={signUpForPlanUrl(plan.key)}>{t('plans.cta.subscribe', { plan: name })}</Link>
      </Button>
    );
  }

  if (state === 'upgrade') {
    return (
      <Button asChild variant={variant} size="lg" fullWidth>
        <Link to={checkoutUrl(plan.key)}>{t('plans.cta.upgrade')}</Link>
      </Button>
    );
  }

  return (
    <Button asChild variant="outline" size="lg" fullWidth>
      <Link to={`/account/plan/change?plan=${plan.key}`}>{t('plans.cta.changeTo', { plan: name })}</Link>
    </Button>
  );
};

/** Plan card of the pricing table ("passe de temporada", docs/design/pricing.md §2.2). */
export const PlanCard = ({ plan, state, className }: PlanCardProps) => {
  const { t } = useTranslation();
  const headingId = useId();
  const isCurrent = state === 'current';
  const name = planName(t, plan.key, plan.name);

  return (
    <article
      aria-labelledby={headingId}
      data-plan={plan.key}
      className={cn(
        'flex h-full flex-col rounded-lg bg-surface p-6',
        plan.highlight ? 'brand-edge shadow-pop' : 'border border-border',
        isCurrent && 'ring-2 ring-secondary ring-offset-2 ring-offset-background',
        className,
      )}
    >
      <div className="flex items-center justify-between gap-2">
        <h3 id={headingId} className="font-display text-xl font-semibold">{name}</h3>
        {isCurrent
          ? <Badge variant="info">{t('plans.yourPlan')}</Badge>
          : plan.highlight && <Badge variant="points">{t('plans.recommended')}</Badge>}
      </div>
      <p className="mt-1 line-clamp-2 text-sm text-muted-foreground">{t(`plans.tagline.${plan.key}`)}</p>

      <p className="mt-4 font-display text-4xl font-bold tabular-nums">
        {formatBrl(plan.price)}
        {plan.price === 0 ? (
          <span className="ml-1 text-base font-normal text-muted-foreground">{t('plans.forever')}</span>
        ) : (
          <>
            <span className="text-base font-normal text-muted-foreground" aria-hidden="true">{t('plans.perMonth')}</span>
            <span className="sr-only"> {t('plans.perMonthSr')}</span>
          </>
        )}
      </p>

      <div className="my-5 h-px bg-border" aria-hidden="true" />
      <PlanFeatureList limits={plan.limits} />

      <div className="mt-auto pt-6">
        <PlanAction plan={plan} state={state} />
      </div>
    </article>
  );
};

export default PlanCard;
