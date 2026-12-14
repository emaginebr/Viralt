import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faCheck } from '@fortawesome/free-solid-svg-icons';
import { cn } from '../../Components/ui';
import { WIZARD_STEPS, type WizardStep } from './wizardState';

export interface CheckoutStepperProps<S extends string = WizardStep> {
  current: S;
  /** Steps in order (default: the 5 checkout steps). */
  steps?: readonly S[];
  /** Label of a step (default: `billing.wizard.steps.{step}`). */
  labelOf?: (step: S) => string;
}

/**
 * Stepper of the payment wizard (docs/design/payment-wizard.md §3, feature 018): `ol` with
 * `aria-current="step"`, completed steps marked with a check. Steps are NOT links: the state lives in
 * the URL and the `resolveStep` guard decides; going back is "Voltar" or the browser back button.
 * Phones show only "Passo n de N · rótulo" plus a progress bar.
 */
export const CheckoutStepper = <S extends string = WizardStep>({ current, steps, labelOf }: CheckoutStepperProps<S>) => {
  const { t } = useTranslation();
  const list = (steps ?? (WIZARD_STEPS as unknown as readonly S[]));
  const label = (step: S): string => (labelOf ? labelOf(step) : t(`billing.wizard.steps.${step}`));
  const currentIndex = Math.max(0, list.indexOf(current));
  const total = list.length;

  return (
    <nav aria-label={t('billing.wizard.steps.label')} className="flex flex-col gap-2">
      <p className="text-sm font-semibold text-muted-foreground sm:hidden" aria-hidden="true">
        {t('billing.wizard.steps.mobile', { n: currentIndex + 1, total, label: label(list[currentIndex]) })}
      </p>
      <div className="h-1.5 overflow-hidden rounded-full bg-surface-2 sm:hidden" aria-hidden="true">
        <div className="h-full rounded-full bg-primary" style={{ width: `${((currentIndex + 1) / total) * 100}%` }} />
      </div>
      <ol className="sr-only flex-wrap items-center gap-2 sm:not-sr-only sm:flex">
        {list.map((step, index) => {
          const done = index < currentIndex;
          const isCurrent = index === currentIndex;
          return (
            <li key={step} aria-current={isCurrent ? 'step' : undefined} className="flex flex-1 items-center gap-2">
              <span
                aria-hidden="true"
                className={cn(
                  'grid size-8 shrink-0 place-items-center rounded-full text-sm font-semibold tabular-nums',
                  done && 'bg-success text-success-foreground',
                  isCurrent && 'bg-primary text-primary-foreground',
                  !done && !isCurrent && 'border border-input text-muted-foreground',
                )}
              >
                {done ? <FontAwesomeIcon icon={faCheck} /> : index + 1}
              </span>
              <span
                className={cn(
                  'text-sm font-semibold',
                  isCurrent ? 'text-foreground' : 'text-muted-foreground',
                  !isCurrent && 'max-lg:sr-only',
                )}
              >
                {label(step)}
                {done && <span className="sr-only">{t('billing.wizard.steps.completed')}</span>}
              </span>
              {index < total - 1 && <span aria-hidden="true" className="h-px flex-1 bg-border" />}
            </li>
          );
        })}
      </ol>
    </nav>
  );
};

export default CheckoutStepper;
