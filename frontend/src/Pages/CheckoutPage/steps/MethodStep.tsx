import { forwardRef, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faBarcode, faCreditCard, faQrcode, faWallet } from '@fortawesome/free-solid-svg-icons';
import type { PaymentMethod, SavedCardInfo } from '../../../types/billing';
import { Alert, Radio, RadioGroup } from '../../../Components/ui';
import { WizardActions, WizardPanel } from '../../../Components/billing/WizardPanel';
import { CardBrandIcon } from '../../../Components/billing/CardBrandIcon';
import { cardLabel } from '../../../Components/billing/billingFormat';
import { toCardBrand } from '../../../Services/paymentRules';
import type { WizardMethod } from '../wizardState';

export interface MethodStepProps {
  methods: PaymentMethod[];
  savedCard: SavedCardInfo | null;
  paymentsEnabled: boolean;
  initial: WizardMethod | null;
  onBack: () => void;
  onNext: (method: WizardMethod) => void;
}

const ICONS = { saved_card: faWallet, credit_card: faCreditCard, pix: faQrcode, boleto: faBarcode } as const;

/**
 * Step 3 "Como você quer pagar" (docs/design/payment-wizard.md §6.3): saved card (preselected), new
 * card, PIX and boleto. Nothing is charged here — the charge only exists at the payment step.
 */
export const MethodStep = forwardRef<HTMLHeadingElement, MethodStepProps>(({
  methods, savedCard, paymentsEnabled, initial, onBack, onNext,
}, ref) => {
  const { t } = useTranslation();
  const cardEnabled = methods.includes('credit_card');
  const options: WizardMethod[] = [
    ...(savedCard && cardEnabled ? (['saved_card'] as WizardMethod[]) : []),
    ...(cardEnabled ? (['credit_card'] as WizardMethod[]) : []),
    ...methods.filter((method) => method !== 'credit_card'),
  ];
  const [selected, setSelected] = useState<WizardMethod | null>(
    initial && options.includes(initial) ? initial : options.includes('saved_card') ? 'saved_card' : null,
  );
  const [error, setError] = useState<string | null>(null);
  const groupRef = useRef<HTMLDivElement>(null);

  const label = (method: WizardMethod): string => {
    if (method === 'saved_card' && savedCard) return cardLabel(t, savedCard);
    if (method === 'credit_card') return t('billing.wizard.method.card');
    return t(`billing.wizard.method.${method}`);
  };
  const hint = (method: WizardMethod): string => {
    if (method === 'saved_card') return t('billing.wizard.method.saved');
    if (method === 'credit_card') return t('billing.wizard.method.cardHint');
    return t(`billing.wizard.method.${method}Hint`);
  };

  const next = (): void => {
    if (!selected) {
      setError(t('billing.wizard.method.required'));
      groupRef.current?.querySelector<HTMLInputElement>('input')?.focus();
      return;
    }
    onNext(selected);
  };

  return (
    <WizardPanel
      ref={ref}
      title={t('billing.wizard.method.title')}
      data-testid="wizard-method"
      footer={<WizardActions back={onBack} next={next} nextDisabled={!paymentsEnabled} />}
    >
      {!paymentsEnabled && <Alert variant="warning">{t('billing.wizard.method.unavailable')}</Alert>}
      <div ref={groupRef}>
        <RadioGroup legend={t('billing.wizard.method.legend')} hideLegend error={error ?? undefined}>
          <div className="grid gap-3 sm:grid-cols-2">
            {options.map((method) => (
              <Radio
                key={method}
                name="wizard-method"
                variant="card"
                value={method}
                checked={selected === method}
                disabled={!paymentsEnabled}
                onChange={() => { setSelected(method); setError(null); }}
                label={(
                  <span className="flex items-center gap-2 font-semibold">
                    {method === 'saved_card' && savedCard
                      ? <CardBrandIcon brand={toCardBrand(savedCard.brand)} />
                      : <FontAwesomeIcon icon={ICONS[method]} aria-hidden="true" className="text-muted-foreground" />}
                    {label(method)}
                  </span>
                )}
                description={hint(method)}
              />
            ))}
          </div>
        </RadioGroup>
      </div>
    </WizardPanel>
  );
});
MethodStep.displayName = 'MethodStep';

export default MethodStep;
