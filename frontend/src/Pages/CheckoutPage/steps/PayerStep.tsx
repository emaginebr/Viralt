import { forwardRef, useState, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import type { BillingProfile } from '../../../types/billing';
import { Alert, Button } from '../../../Components/ui';
import { WizardActions, WizardPanel } from '../../../Components/billing/WizardPanel';
import { PayerForm } from '../../../Components/billing/PayerForm';

export interface PayerStepProps {
  profile: BillingProfile | null;
  /** Name suggested for a new payer (the account name). */
  defaultName: string;
  hasSavedCard: boolean;
  saving: boolean;
  /** Error of the last save (Alert). */
  error?: ReactNode;
  /** Notice shown above the form (e.g. payer data required by the API). */
  notice?: ReactNode;
  onSave: (profile: BillingProfile) => Promise<boolean>;
  onBack: () => void;
  onNext: () => void;
}

/**
 * Step 2 "Quem está pagando" (docs/design/payment-wizard.md §6.2): without a profile, the full
 * `PayerForm` (saving moves forward); with a profile, a summary with "Editar", which swaps the
 * summary for the form on the page itself (local state), never a modal.
 */
export const PayerStep = forwardRef<HTMLHeadingElement, PayerStepProps>(({
  profile, defaultName, hasSavedCard, saving, error, notice, onSave, onBack, onNext,
}, ref) => {
  const { t } = useTranslation();
  const [editing, setEditing] = useState(!profile);
  const showForm = editing || !profile;

  const save = async (next: BillingProfile): Promise<void> => {
    const ok = await onSave(next);
    if (ok) setEditing(false);
  };

  return (
    <WizardPanel
      ref={ref}
      title={t('billing.wizard.payer.title')}
      description={t('billing.wizard.payer.desc')}
      data-testid="wizard-payer"
      footer={showForm ? <WizardActions back={onBack} /> : <WizardActions back={onBack} next={onNext} />}
    >
      {notice}
      {showForm ? (
        <PayerForm
          idPrefix="checkout-payer"
          initialName={profile?.name ?? defaultName}
          submitLabel={t('billing.wizard.actions.next')}
          submitting={saving}
          error={error}
          notice={profile && hasSavedCard ? <Alert variant="warning">{t('billing.payer.removesCard')}</Alert> : null}
          onSubmit={save}
          secondaryAction={profile ? (
            <Button type="button" variant="ghost" size="sm" onClick={() => setEditing(false)} disabled={saving}>
              {t('billing.wizard.payer.cancelEdit')}
            </Button>
          ) : null}
        />
      ) : (
        <div className="flex flex-wrap items-start justify-between gap-3 rounded-lg bg-surface-2 p-4" data-testid="payer-summary">
          <dl className="grid gap-1 text-sm">
            <div className="flex gap-2">
              <dt className="sr-only">{t('billing.payer.name')}</dt>
              <dd className="font-semibold">{profile.name}</dd>
            </div>
            <div className="flex gap-2">
              <dt className="sr-only">{t('billing.payer.document')}</dt>
              <dd className="tabular-nums text-muted-foreground">{profile.cpfCnpj}</dd>
            </div>
          </dl>
          <Button type="button" variant="ghost" size="sm" onClick={() => setEditing(true)}>
            {t('billing.wizard.payer.edit')}
          </Button>
        </div>
      )}
    </WizardPanel>
  );
});
PayerStep.displayName = 'PayerStep';

export default PayerStep;
