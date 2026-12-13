import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import type { BillingProfile, CardHolderInput, CreditCardInput, SavedCardInfo } from '../../types/billing';
import { useBilling } from '../../hooks/useBilling';
import { useAuth } from '../../hooks/useAuth';
import { Alert, Modal } from '../../Components/ui';
import { CreditCardForm } from '../../Components/billing/CreditCardForm';
import { toBillingError } from '../../Components/billing/billingErrors';

export interface ChangeCardModalProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  savedCard: SavedCardInfo | null;
  profile: BillingProfile | null;
  onSavedCardChange: (card: SavedCardInfo | null) => void;
  /** The card of the subscription changed (reload the subscription). */
  onSubscriptionCardChange: () => void;
}

/**
 * "Trocar cartão" (docs/design/account-plan.md §4.5), shared by `NextChargeCard` and
 * `PaymentMethodCard`. `PUT api/Billing/subscription/card`: the card of the next charges always
 * changes; it only becomes the saved card when `cardSaved` is true. `cardSaved: false` (e.g. the
 * server cannot keep cards right now) is not an error: the message is shown as a warning.
 */
export const ChangeCardModal = ({
  open, onOpenChange, savedCard, profile, onSavedCardChange, onSubscriptionCardChange,
}: ChangeCardModalProps) => {
  const { t } = useTranslation();
  const { user } = useAuth();
  const { updateSubscriptionCard } = useBilling();
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => { if (open) setError(null); }, [open]);

  const changeCard = async (creditCard: CreditCardInput, holder: CardHolderInput, saveCard: boolean) => {
    setSaving(true);
    setError(null);
    try {
      const result = await updateSubscriptionCard(creditCard, holder, saveCard);
      if (!result.sucesso) throw new Error(result.mensagem ?? t('billing.errors.genericText'));
      if (result.cardSaved === true && result.card) onSavedCardChange(result.card);
      onSubscriptionCardChange();
      toast.success(t('billing.account.cardChanged'));
      if (result.cardSaved === false) toast.warning(result.cardSavedMessage ?? t('billing.card.notSavedChange'));
      onOpenChange(false);
    } catch (err) {
      setError(toBillingError(t, err).message);
    } finally {
      setSaving(false);
    }
  };

  return (
    <Modal
      open={open}
      onOpenChange={onOpenChange}
      title={t('billing.account.changeCardTitle')}
      size="md"
    >
      {open && (
        <CreditCardForm
          submitLabel={t('billing.account.changeCardSubmit')}
          payer={{ name: profile?.name ?? user?.name ?? '', email: user?.email ?? '', cpfCnpj: null }}
          submitting={saving}
          error={error ? <Alert variant="danger">{error}</Alert> : null}
          showSaveOption
          replacesCard={savedCard}
          onSubmit={(creditCard, holder, saveCard) => changeCard(creditCard, holder, saveCard)}
          idPrefix="change-card"
        />
      )}
    </Modal>
  );
};

export default ChangeCardModal;
