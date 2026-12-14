import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faCheck, faXmark } from '@fortawesome/free-solid-svg-icons';
import type { PlanLimits } from '../../types/billing';
import { planFeatureItems } from './PlanFeatureList';

type Translate = (key: string, options?: Record<string, unknown>) => string;

/**
 * What is lost and what stays when moving from `current` to `target` limits, with the same lines
 * as the plan cards (`planFeatureItems`): lost = included now and different (or missing) after.
 */
export const planDiff = (t: Translate, current: PlanLimits, target: PlanLimits): { lost: string[]; kept: string[] } => {
  const before = planFeatureItems(t, current);
  const after = planFeatureItems(t, target);
  const lost = before
    .filter((item) => {
      const next = after.find((other) => other.key === item.key);
      return item.included && (!next || !next.included || next.text !== item.text);
    })
    .map((item) => item.text);
  const kept = after
    .filter((item) => {
      const prev = before.find((other) => other.key === item.key);
      return item.included && prev !== undefined && prev.included && prev.text === item.text;
    })
    .map((item) => item.text);
  return { lost, kept };
};

/** "O que você perde" (✕ danger) / "O que fica" (✓ success) — docs/design/payment-wizard.md §8 and §10. */
export const PlanChangeLists = ({ lost, kept }: { lost: string[]; kept: string[] }) => {
  const { t } = useTranslation();
  return (
    <div className="grid gap-4 sm:grid-cols-2">
      <div className="flex flex-col gap-2">
        <h3 className="text-sm font-semibold">{t('billing.wizard.cancel.lose')}</h3>
        <ul className="flex flex-col gap-1.5 text-sm" data-testid="change-lost">
          {lost.map((line) => (
            <li key={line} className="flex gap-2">
              <FontAwesomeIcon icon={faXmark} aria-hidden="true" className="mt-0.5 text-danger" />
              <span>{line}</span>
            </li>
          ))}
        </ul>
      </div>
      <div className="flex flex-col gap-2">
        <h3 className="text-sm font-semibold">{t('billing.wizard.cancel.keep')}</h3>
        <ul className="flex flex-col gap-1.5 text-sm" data-testid="change-kept">
          {kept.map((line) => (
            <li key={line} className="flex gap-2">
              <FontAwesomeIcon icon={faCheck} aria-hidden="true" className="mt-0.5 text-success" />
              <span>{line}</span>
            </li>
          ))}
        </ul>
      </div>
    </div>
  );
};

export default PlanChangeLists;
