import { useRef, useState, type FormEvent, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faLock } from '@fortawesome/free-solid-svg-icons';
import type { CardHolderInput, CreditCardInput, SavedCardInfo } from '../../types/billing';
import {
  detectCardBrand,
  formatCardNumber,
  formatCpfCnpj,
  formatExpiry,
  formatPhone,
  formatPostalCode,
  isValidCardNumber,
  isValidCpfCnpj,
  isValidCvv,
  onlyDigits,
  parseExpiry,
} from '../../Services/paymentRules';
import { Button, Checkbox, Input } from '../ui';
import { CardBrandIcon } from './CardBrandIcon';
import { cardLabel } from './billingFormat';

/** Payer used when "O titular é o mesmo pagador" is checked. */
export interface CardPayer {
  name: string;
  email: string;
  /** Raw CPF/CNPJ when typed in this session; null when only the masked one is known. */
  cpfCnpj: string | null;
}

export interface CreditCardFormProps {
  /** Text of the submit button ("Pagar R$ 99,90", "Salvar cartão"). */
  submitLabel: string;
  /** Show "Salvar este cartão" (unchecked by default). The card change always saves. */
  showSaveOption?: boolean;
  /** Saved card that a new saved card would replace (hint under the checkbox). */
  replacesCard?: SavedCardInfo | null;
  payer: CardPayer;
  submitting?: boolean;
  disabled?: boolean;
  /** Error of the last attempt (refused card…), rendered above the fields. */
  error?: ReactNode;
  /**
   * Receives the card for ONE request. The form clears every card field right after the promise
   * settles (success or refusal); nothing is kept outside this component's local state.
   */
  onSubmit: (card: CreditCardInput, holder: CardHolderInput, saveCard: boolean) => Promise<unknown>;
  idPrefix?: string;
}

type FieldKey =
  | 'number' | 'holderName' | 'expiry' | 'ccv' | 'postalCode' | 'addressNumber' | 'phone'
  | 'ownerName' | 'ownerEmail' | 'ownerCpfCnpj';

const FIELD_ORDER: FieldKey[] = [
  'number', 'holderName', 'expiry', 'ccv', 'ownerName', 'ownerEmail', 'ownerCpfCnpj', 'postalCode', 'addressNumber', 'phone',
];

const EMAIL_RE = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

/**
 * Credit card form of the checkout (docs/design/pricing.md §4.5, payment skill rules): every
 * field lives in this component's `useState` only — never in a Context, storage, URL or log — and
 * is cleared after each submit and on unmount (local state dies with the component).
 */
export const CreditCardForm = ({
  submitLabel,
  showSaveOption = false,
  replacesCard = null,
  payer,
  submitting = false,
  disabled = false,
  error,
  onSubmit,
  idPrefix = 'card',
}: CreditCardFormProps) => {
  const { t } = useTranslation();
  const [number, setNumber] = useState('');
  const [holderName, setHolderName] = useState('');
  const [expiry, setExpiry] = useState('');
  const [ccv, setCcv] = useState('');
  const [postalCode, setPostalCode] = useState('');
  const [addressNumber, setAddressNumber] = useState('');
  const [phone, setPhone] = useState('');
  const [sameAsPayer, setSameAsPayer] = useState(true);
  const [ownerName, setOwnerName] = useState('');
  const [ownerEmail, setOwnerEmail] = useState('');
  const [ownerCpfCnpj, setOwnerCpfCnpj] = useState('');
  const [saveCard, setSaveCard] = useState(false);
  const [errors, setErrors] = useState<Partial<Record<FieldKey, string>>>({});
  const formRef = useRef<HTMLFormElement>(null);

  const brand = detectCardBrand(number);
  const needsOwnerCpf = !sameAsPayer || !payer.cpfCnpj;

  const clearCard = (): void => {
    setNumber('');
    setHolderName('');
    setExpiry('');
    setCcv('');
    setSaveCard(false);
  };

  const validate = (): Partial<Record<FieldKey, string>> => {
    const next: Partial<Record<FieldKey, string>> = {};
    if (!isValidCardNumber(number)) next.number = t('billing.cardForm.errors.number');
    if (!holderName.trim()) next.holderName = t('billing.cardForm.errors.holderName');
    if (!parseExpiry(expiry)) next.expiry = t('billing.cardForm.errors.expiry');
    if (!isValidCvv(ccv, brand)) next.ccv = t('billing.cardForm.errors.ccv');
    if (!sameAsPayer && !ownerName.trim()) next.ownerName = t('billing.cardForm.errors.ownerName');
    if (!sameAsPayer && !EMAIL_RE.test(ownerEmail.trim())) next.ownerEmail = t('billing.cardForm.errors.ownerEmail');
    if (needsOwnerCpf && !isValidCpfCnpj(ownerCpfCnpj)) next.ownerCpfCnpj = t('billing.errors.cpfCnpj');
    if (onlyDigits(postalCode).length !== 8) next.postalCode = t('billing.cardForm.errors.postalCode');
    if (!addressNumber.trim()) next.addressNumber = t('billing.cardForm.errors.addressNumber');
    const phoneDigits = onlyDigits(phone).length;
    if (phoneDigits < 10 || phoneDigits > 11) next.phone = t('billing.cardForm.errors.phone');
    return next;
  };

  const handleSubmit = async (event: FormEvent<HTMLFormElement>): Promise<void> => {
    event.preventDefault();
    if (submitting || disabled) return;
    const found = validate();
    setErrors(found);
    const first = FIELD_ORDER.find((key) => found[key]);
    if (first) {
      formRef.current?.querySelector<HTMLInputElement>(`#${idPrefix}-${first}`)?.focus();
      return;
    }
    const exp = parseExpiry(expiry);
    if (!exp) return;
    const card: CreditCardInput = {
      holderName: holderName.trim(),
      number: onlyDigits(number),
      expiryMonth: exp.month,
      expiryYear: exp.year,
      ccv: onlyDigits(ccv),
    };
    const holder: CardHolderInput = {
      name: sameAsPayer ? payer.name : ownerName.trim(),
      email: sameAsPayer ? payer.email : ownerEmail.trim(),
      cpfCnpj: onlyDigits(needsOwnerCpf ? ownerCpfCnpj : payer.cpfCnpj ?? ''),
      postalCode: onlyDigits(postalCode),
      addressNumber: addressNumber.trim(),
      phone: onlyDigits(phone),
    };
    try {
      await onSubmit(card, holder, showSaveOption && saveCard);
    } finally {
      // Success or refusal: the card number, expiry and code never outlive the request.
      clearCard();
    }
  };

  const id = (key: FieldKey): string => `${idPrefix}-${key}`;

  return (
    <form ref={formRef} noValidate onSubmit={(event) => { void handleSubmit(event); }} className="flex flex-col gap-5">
      {error}
      <fieldset disabled={disabled || submitting} className="grid min-w-0 gap-4 sm:grid-cols-2">
        <legend className="sr-only">{t('billing.cardForm.legend')}</legend>
        <Input
          id={id('number')}
          label={t('billing.cardForm.number')}
          autoComplete="cc-number"
          inputMode="numeric"
          value={number}
          onChange={(event) => setNumber(formatCardNumber(event.target.value))}
          error={errors.number}
          rightSlot={<CardBrandIcon brand={brand} className="mr-3 text-xl" />}
          wrapperClassName="sm:col-span-2"
          required
        />
        <Input
          id={id('holderName')}
          label={t('billing.cardForm.holderName')}
          autoComplete="cc-name"
          value={holderName}
          onChange={(event) => setHolderName(event.target.value.toUpperCase())}
          error={errors.holderName}
          wrapperClassName="sm:col-span-2"
          required
        />
        <Input
          id={id('expiry')}
          label={t('billing.cardForm.expiry')}
          autoComplete="cc-exp"
          inputMode="numeric"
          placeholder={t('billing.cardForm.expiryPlaceholder')}
          value={expiry}
          onChange={(event) => setExpiry(formatExpiry(event.target.value))}
          error={errors.expiry}
          required
        />
        <Input
          id={id('ccv')}
          label={t('billing.cardForm.ccv')}
          autoComplete="cc-csc"
          inputMode="numeric"
          hint={t('billing.cardForm.ccvHint')}
          value={ccv}
          onChange={(event) => setCcv(onlyDigits(event.target.value).slice(0, 4))}
          error={errors.ccv}
          required
        />
      </fieldset>

      <fieldset disabled={disabled || submitting} className="grid min-w-0 gap-4 sm:grid-cols-2">
        <legend className="mb-2 text-sm font-semibold">{t('billing.cardForm.holderLegend')}</legend>
        <Checkbox
          label={t('billing.cardForm.sameAsPayer')}
          checked={sameAsPayer}
          onChange={(event) => setSameAsPayer(event.target.checked)}
          wrapperClassName="sm:col-span-2"
        />
        {!sameAsPayer && (
          <>
            <Input
              id={id('ownerName')}
              label={t('billing.cardForm.ownerName')}
              autoComplete="name"
              value={ownerName}
              onChange={(event) => setOwnerName(event.target.value)}
              error={errors.ownerName}
              wrapperClassName="sm:col-span-2"
              required
            />
            <Input
              id={id('ownerEmail')}
              type="email"
              label={t('billing.cardForm.ownerEmail')}
              autoComplete="email"
              value={ownerEmail}
              onChange={(event) => setOwnerEmail(event.target.value)}
              error={errors.ownerEmail}
              required
            />
          </>
        )}
        {needsOwnerCpf && (
          <Input
            id={id('ownerCpfCnpj')}
            label={sameAsPayer ? t('billing.cardForm.payerCpfCnpj') : t('billing.cardForm.ownerCpfCnpj')}
            inputMode="numeric"
            value={ownerCpfCnpj}
            onChange={(event) => setOwnerCpfCnpj(formatCpfCnpj(event.target.value))}
            error={errors.ownerCpfCnpj}
            required
          />
        )}
        <Input
          id={id('postalCode')}
          label={t('billing.cardForm.postalCode')}
          autoComplete="postal-code"
          inputMode="numeric"
          value={postalCode}
          onChange={(event) => setPostalCode(formatPostalCode(event.target.value))}
          error={errors.postalCode}
          required
        />
        <Input
          id={id('addressNumber')}
          label={t('billing.cardForm.addressNumber')}
          value={addressNumber}
          onChange={(event) => setAddressNumber(event.target.value.slice(0, 20))}
          error={errors.addressNumber}
          required
        />
        <Input
          id={id('phone')}
          type="tel"
          label={t('billing.cardForm.phone')}
          autoComplete="tel-national"
          inputMode="tel"
          value={phone}
          onChange={(event) => setPhone(formatPhone(event.target.value))}
          error={errors.phone}
          required
        />
      </fieldset>

      {showSaveOption && (
        <Checkbox
          label={t('billing.cardForm.saveCard')}
          description={replacesCard ? t('billing.cardForm.replacesCard', { card: cardLabel(t, replacesCard) }) : undefined}
          checked={saveCard}
          disabled={disabled || submitting}
          onChange={(event) => setSaveCard(event.target.checked)}
        />
      )}

      <Button
        type="submit"
        variant="primary"
        size="lg"
        fullWidth
        disabled={disabled}
        loading={submitting}
        loadingText={t('billing.checkout.processing')}
      >
        {submitLabel}
      </Button>
      <p className="flex items-start gap-2 text-xs text-muted-foreground">
        <FontAwesomeIcon icon={faLock} aria-hidden="true" className="mt-0.5" />
        <span>{t('billing.card.securityNote')}</span>
      </p>
    </form>
  );
};

export default CreditCardForm;
