import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faCheck } from '@fortawesome/free-solid-svg-icons';
import { cn } from '../../Components/ui';

export type CheckoutStep = 'payer' | 'payment' | 'confirm';
const STEPS: CheckoutStep[] = ['payer', 'payment', 'confirm'];

/** Stepper of the checkout (docs/design/pricing.md §4.1): steps live in the page state, not the URL. */
export const CheckoutStepper = ({ current }: { current: CheckoutStep }) => {
  const { t } = useTranslation();
  const currentIndex = STEPS.indexOf(current);
  return (
    <ol aria-label={t('billing.checkout.stepsLabel')} className="flex flex-wrap gap-2">
      {STEPS.map((step, index) => {
        const done = index < currentIndex;
        const active = index === currentIndex;
        return (
          <li
            key={step}
            aria-current={active ? 'step' : undefined}
            className="flex items-center gap-2 text-sm font-semibold"
          >
            <span
              aria-hidden="true"
              className={cn(
                'flex size-7 items-center justify-center rounded-full text-xs',
                active || done ? 'bg-secondary text-secondary-foreground' : 'bg-muted text-muted-foreground',
              )}
            >
              {done ? <FontAwesomeIcon icon={faCheck} /> : index + 1}
            </span>
            <span className={cn(!active && 'max-sm:sr-only', !active && !done && 'text-muted-foreground')}>
              {t(`billing.checkout.steps.${step}`)}
              {done && <span className="sr-only"> ({t('billing.checkout.stepDone')})</span>}
            </span>
            {index < STEPS.length - 1 && <span aria-hidden="true" className="mx-1 h-px w-6 bg-border" />}
          </li>
        );
      })}
    </ol>
  );
};

export default CheckoutStepper;
