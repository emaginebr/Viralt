import { useRef, useState, type FormEvent, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import type { BillingProfile } from '../../types/billing';
import { formatCpfCnpj, isValidCpfCnpj, onlyDigits } from '../../Services/paymentRules';
import { Button, Input } from '../ui';

export interface PayerFormProps {
  initialName: string;
  submitLabel: string;
  submitting?: boolean;
  /** Rendered between the fields and the button (e.g. "Ao trocar o CPF/CNPJ, o cartão salvo é removido."). */
  notice?: ReactNode;
  /** Error of the last attempt (API message). */
  error?: ReactNode;
  /** Receives the name and the CPF/CNPJ digits. */
  onSubmit: (profile: BillingProfile) => Promise<unknown>;
  idPrefix?: string;
  /** Extra action next to the submit button (e.g. "Cancelar" in the modal). */
  secondaryAction?: ReactNode;
}

/**
 * Payer data (docs/design/pricing.md §4.3 and §3.6): name + CPF or CNPJ, validated by the check
 * digits before sending. The document is typed again on every change (the API only returns it masked).
 */
export const PayerForm = ({
  initialName,
  submitLabel,
  submitting = false,
  notice,
  error,
  onSubmit,
  idPrefix = 'payer',
  secondaryAction,
}: PayerFormProps) => {
  const { t } = useTranslation();
  const [name, setName] = useState(initialName);
  const [cpfCnpj, setCpfCnpj] = useState('');
  const [errors, setErrors] = useState<{ name?: string; cpfCnpj?: string }>({});
  const nameRef = useRef<HTMLInputElement>(null);
  const docRef = useRef<HTMLInputElement>(null);

  const handleSubmit = async (event: FormEvent<HTMLFormElement>): Promise<void> => {
    event.preventDefault();
    if (submitting) return;
    const next: { name?: string; cpfCnpj?: string } = {};
    if (name.trim().length < 3) next.name = t('billing.payer.errors.name');
    if (!isValidCpfCnpj(cpfCnpj)) next.cpfCnpj = t('billing.errors.cpfCnpj');
    setErrors(next);
    if (next.name) { nameRef.current?.focus(); return; }
    if (next.cpfCnpj) { docRef.current?.focus(); return; }
    await onSubmit({ name: name.trim(), cpfCnpj: onlyDigits(cpfCnpj) });
  };

  return (
    <form noValidate onSubmit={(event) => { void handleSubmit(event); }} className="flex flex-col gap-4">
      {error}
      <Input
        ref={nameRef}
        id={`${idPrefix}-name`}
        label={t('billing.payer.name')}
        autoComplete="name"
        value={name}
        onChange={(event) => setName(event.target.value)}
        error={errors.name}
        disabled={submitting}
        required
      />
      <Input
        ref={docRef}
        id={`${idPrefix}-document`}
        label={t('billing.payer.document')}
        hint={t('billing.payer.documentHint')}
        inputMode="numeric"
        value={cpfCnpj}
        onChange={(event) => setCpfCnpj(formatCpfCnpj(event.target.value))}
        error={errors.cpfCnpj}
        disabled={submitting}
        required
      />
      {notice}
      <div className="flex flex-wrap justify-end gap-3">
        {secondaryAction}
        <Button type="submit" variant="primary" loading={submitting}>{submitLabel}</Button>
      </div>
    </form>
  );
};

export default PayerForm;
