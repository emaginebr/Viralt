import { useTranslation } from 'react-i18next';
import type { SavedCardInfo } from '../../types/billing';
import { toCardBrand } from '../../Services/paymentRules';
import { Button } from '../ui';
import { CardBrandIcon } from './CardBrandIcon';
import { cardLabel, cardSrLabel } from './billingFormat';

export interface SavedCardOptionProps {
  card: SavedCardInfo;
  /** "Pagar R$ 99,90 com Visa •••• 4242". */
  amountLabel: string;
  submitting?: boolean;
  disabled?: boolean;
  onPay: () => void;
  onUseAnother: () => void;
}

/**
 * Payment with the saved card (docs/design/pricing.md §4.6): no form and no security code — the
 * API charges the stored reference (`useSavedCard: true`).
 */
export const SavedCardOption = ({ card, amountLabel, submitting = false, disabled = false, onPay, onUseAnother }: SavedCardOptionProps) => {
  const { t } = useTranslation();
  return (
    <div className="flex flex-col gap-4 rounded-lg border border-border bg-surface p-5">
      <p className="flex items-center gap-3">
        <CardBrandIcon brand={toCardBrand(card.brand)} className="text-3xl" />
        <span aria-hidden="true">{t('billing.savedCard.chargeOn', { card: cardLabel(t, card) })}</span>
        <span className="sr-only">{t('billing.savedCard.chargeOn', { card: cardSrLabel(t, card) })}</span>
      </p>
      <Button variant="primary" size="lg" fullWidth onClick={onPay} loading={submitting} disabled={disabled} loadingText={t('billing.checkout.processing')}>
        {amountLabel}
      </Button>
      <Button variant="ghost" size="sm" className="self-start" onClick={onUseAnother} disabled={submitting}>
        {t('billing.savedCard.useAnother')}
      </Button>
    </div>
  );
};

export default SavedCardOption;
