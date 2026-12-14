import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faCreditCard, faLock, faPen } from '@fortawesome/free-solid-svg-icons';
import type { BillingProfile, SavedCardInfo, SubscriptionInfo } from '../../types/billing';
import { useBilling } from '../../hooks/useBilling';
import { Alert, Button, Card } from '../../Components/ui';
import { CardBrandIcon } from '../../Components/billing/CardBrandIcon';
import { cardLabel, cardSrLabel } from '../../Components/billing/billingFormat';
import { toBillingError } from '../../Components/billing/billingErrors';
import { toCardBrand } from '../../Services/paymentRules';
import { blockTitleClasses } from './planPageUtils';
import { CARD_CHANGE_URL } from './NextChargeCard';

export const PAYER_EDIT_URL = '/account/plan/payer';

export interface PaymentMethodCardProps {
  subscription: SubscriptionInfo;
  savedCard: SavedCardInfo | null;
  profile: BillingProfile | null;
  paymentsEnabled: boolean;
  onSavedCardChange: (card: SavedCardInfo | null) => void;
}

/**
 * "Pagamento" (docs/design/account-plan.md §4.5, feature 018): saved card ("Trocar cartão" →
 * `/account/plan/card`, removal confirmed inline — never a modal) and the billing details
 * ("Editar" → `/account/plan/payer`).
 */
export const PaymentMethodCard = ({
  subscription, savedCard, profile, paymentsEnabled, onSavedCardChange,
}: PaymentMethodCardProps) => {
  const { t } = useTranslation();
  const { removeSavedCard } = useBilling();
  const [confirmingRemove, setConfirmingRemove] = useState(false);
  const [removing, setRemoving] = useState(false);

  const isFree = subscription.planKey === 'free';
  const paysByCard = subscription.paymentMethod === 'credit_card' && !isFree;
  const card = savedCard ?? subscription.card;

  const remove = async () => {
    setRemoving(true);
    try {
      const result = await removeSavedCard();
      if (!result.sucesso) throw new Error(result.mensagem ?? t('billing.errors.genericText'));
      onSavedCardChange(null);
      setConfirmingRemove(false);
      toast.success(t('billing.account.cardRemoved'));
    } catch (err) {
      toast.error(toBillingError(t, err).message);
    } finally {
      setRemoving(false);
    }
  };

  return (
    <Card as="section" aria-labelledby="payment-method-title" className="flex flex-col lg:col-span-5">
      <h2 id="payment-method-title" className={`${blockTitleClasses} px-5 pt-5 md:px-6 md:pt-6`}>
        {t('billing.account.paymentTitle')}
      </h2>

      <div className="flex flex-col gap-3 p-5 md:px-6" data-testid="saved-card">
        <h3 className="text-sm font-semibold">{t('billing.account.savedCardTitle')}</h3>
        {card ? (
          <>
            <div className="flex flex-wrap items-center justify-between gap-3">
              <p className="inline-flex items-center gap-2">
                <CardBrandIcon brand={toCardBrand(card.brand)} className="text-2xl" />
                <span aria-hidden="true" className="font-semibold tabular-nums">{cardLabel(t, card)}</span>
                <span className="sr-only">{cardSrLabel(t, card)}</span>
              </p>
              <div className="flex flex-wrap gap-2">
                {paysByCard && paymentsEnabled && (
                  <Button asChild variant="outline" size="sm">
                    <Link to={CARD_CHANGE_URL}>
                      {t('billing.account.changeCardShort')}
                      <span className="sr-only"> {cardSrLabel(t, card)}</span>
                    </Link>
                  </Button>
                )}
                {savedCard && !confirmingRemove && (
                  <Button variant="ghost" size="sm" onClick={() => setConfirmingRemove(true)}>
                    {t('billing.account.removeCard')}
                  </Button>
                )}
              </div>
            </div>
            {savedCard && confirmingRemove && (
              <Alert
                variant="warning"
                title={t('billing.account.removeCardTitle')}
                id="remove-card-confirm"
                action={(
                  <div className="flex flex-wrap gap-2">
                    <Button variant="danger" size="sm" loading={removing} onClick={() => { void remove(); }}>
                      {t('billing.account.removeCardConfirm')}
                    </Button>
                    <Button variant="outline" size="sm" disabled={removing} onClick={() => setConfirmingRemove(false)}>
                      {t('billing.wizard.card.keep')}
                    </Button>
                  </div>
                )}
              >
                {paysByCard ? t('billing.account.removeCardBodyRenewal') : t('billing.account.removeCardBody')}
              </Alert>
            )}
            <p className="flex items-start gap-2 text-xs text-muted-foreground">
              <FontAwesomeIcon icon={faLock} aria-hidden="true" className="mt-0.5" />
              {t('billing.card.securityNote')}
            </p>
          </>
        ) : (
          <div className="flex items-center gap-3 rounded-md border border-dashed border-input p-3">
            <FontAwesomeIcon icon={faCreditCard} aria-hidden="true" className="text-xl text-muted-foreground" />
            <p className="text-sm text-muted-foreground">
              {isFree ? t('billing.account.noSavedCardFree') : t('billing.account.noSavedCard')}
            </p>
          </div>
        )}
      </div>

      <div className="mt-auto flex flex-wrap items-center justify-between gap-3 border-t border-border p-5 md:px-6" data-testid="payer-profile">
        <div className="min-w-0">
          <h3 className="text-sm font-semibold">{t('billing.account.payerTitle')}</h3>
          <p className="truncate text-sm text-muted-foreground">
            {profile ? (
              <>{profile.name} · <span className="tabular-nums">{profile.cpfCnpj}</span></>
            ) : t('billing.account.noPayer')}
          </p>
        </div>
        {profile && (
          <Button asChild variant="ghost" size="sm" leftIcon={<FontAwesomeIcon icon={faPen} aria-hidden="true" />}>
            <Link to={PAYER_EDIT_URL}>{t('billing.account.editPayer')}</Link>
          </Button>
        )}
      </div>
    </Card>
  );
};

export default PaymentMethodCard;
