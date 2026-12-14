import { forwardRef } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import type { PlanInfo, PlanKey, PlanPreviewInfo } from '../../../types/billing';
import { Alert, Button } from '../../../Components/ui';
import { WizardActions, WizardPanel } from '../../../Components/billing/WizardPanel';
import { PlanFeatureList } from '../../../Components/billing/PlanFeatureList';
import { formatBrl, planName, planShortLine } from '../../../Components/billing/planFormat';
import { PLAN_CHANGE_URL } from '../wizardState';

export interface PlanStepProps {
  plan: PlanInfo;
  preview: PlanPreviewInfo | null;
  /** Effective plan of the account (for the proration credit line). */
  currentPlanKey: PlanKey | null;
  onNext: () => void;
}

/**
 * Step 1 "Confira seu plano" (docs/design/payment-wizard.md §6.1): the plan, its price and features,
 * the proration credit of an upgrade and "Trocar plano" (a page, not a modal). Nothing is charged.
 */
export const PlanStep = forwardRef<HTMLHeadingElement, PlanStepProps>(({ plan, preview, currentPlanKey, onNext }, ref) => {
  const { t } = useTranslation();
  const name = planName(t, plan.key, plan.name);
  const credit = preview?.prorationCredit ?? 0;

  return (
    <WizardPanel
      ref={ref}
      title={t('billing.wizard.plan.title')}
      description={t('billing.wizard.plan.desc')}
      data-testid="wizard-plan"
      footer={<WizardActions next={onNext} />}
    >
      <div className="flex flex-col gap-3 rounded-lg bg-surface-2 p-4">
        <div className="flex flex-wrap items-baseline justify-between gap-3">
          <p className="font-display text-xl font-semibold">{name}</p>
          <p className="tabular-nums">
            <span className="font-display text-2xl font-bold">{formatBrl(plan.price)}</span>
            <span className="text-sm text-muted-foreground">{t('billing.wizard.plan.perMonth')}</span>
          </p>
        </div>
        <p className="text-sm text-muted-foreground">{planShortLine(t, plan.limits)}</p>
        <PlanFeatureList limits={plan.limits} />
      </div>

      {credit > 0 && currentPlanKey && (
        <Alert variant="info">
          {t('billing.wizard.plan.credit', { current: planName(t, currentPlanKey), amount: formatBrl(credit) })}
        </Alert>
      )}

      <div>
        <Button asChild variant="ghost" size="sm">
          <Link to={`${PLAN_CHANGE_URL}?plan=${plan.key}`}>{t('billing.wizard.plan.change')}</Link>
        </Button>
      </div>
    </WizardPanel>
  );
});
PlanStep.displayName = 'PlanStep';

export default PlanStep;
