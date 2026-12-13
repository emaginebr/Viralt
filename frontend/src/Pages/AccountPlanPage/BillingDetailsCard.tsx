import { useState, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faLock } from '@fortawesome/free-solid-svg-icons';
import type { BillingProfile, CardHolderInput, CreditCardInput, SavedCardInfo, SubscriptionInfo } from '../../types/billing';
import { useBilling } from '../../hooks/useBilling';
import { useAuth } from '../../hooks/useAuth';
import { Alert, Button, Card, CardContent, Modal, useConfirm } from '../../Components/ui';
import { CreditCardForm } from '../../Components/billing/CreditCardForm';
import { PayerForm } from '../../Components/billing/PayerForm';
import { CardBrandIcon } from '../../Components/billing/CardBrandIcon';
import { toCardBrand } from '../../Services/paymentRules';
import { formatBrl } from '../../Components/billing/planFormat';
import { cardLabel, cardSrLabel, formatBillingDate, paymentMethodLabel } from '../../Components/billing/billingFormat';
import { toBillingError } from '../../Components/billing/billingErrors';

export interface BillingDetailsCardProps {
  subscription: SubscriptionInfo;
  savedCard: SavedCardInfo | null;
  profile: BillingProfile | null;
  paymentsEnabled: boolean;
  onSavedCardChange: (card: SavedCardInfo | null) => void;
  onProfileChange: (profile: BillingProfile | null) => void;
  /** The card of the subscription changed (reload the subscription). */
  onSubscriptionCardChange?: () => void;
}

const Row = ({ label, children }: { label: string; children: ReactNode }) => (
  <div className="flex flex-col gap-1 border-b border-border py-3 last:border-0 sm:flex-row sm:justify-between sm:gap-4">
    <dt className="text-muted-foreground">{label}</dt>
    <dd className="font-semibold tabular-nums sm:text-right">{children}</dd>
  </div>
);

/**
 * "Cobrança" (docs/design/pricing.md §3.5 and §3.7): next charge, payment method, saved card
 * (change / remove) and payer data. The card form lives in its own local state inside the modal.
 */
export const BillingDetailsCard = ({
  subscription, savedCard, profile, paymentsEnabled, onSavedCardChange, onProfileChange, onSubscriptionCardChange,
}: BillingDetailsCardProps) => {
  const { t, i18n } = useTranslation();
  const confirm = useConfirm();
  const { user } = useAuth();
  const { removeSavedCard, updateSubscriptionCard, updateProfile } = useBilling();
  const [cardModal, setCardModal] = useState(false);
  const [profileModal, setProfileModal] = useState(false);
  const [cardError, setCardError] = useState<string | null>(null);
  const [profileError, setProfileError] = useState<string | null>(null);
  const [savingCard, setSavingCard] = useState(false);
  const [savingProfile, setSavingProfile] = useState(false);
  const [removing, setRemoving] = useState(false);

  const isFree = subscription.planKey === 'free';
  const nextDate = formatBillingDate(subscription.nextDueDate, i18n.language);
  const nextCharge = subscription.cancelAtPeriodEnd || isFree
    ? t('billing.account.noNextCharge')
    : subscription.nextChargeAmount !== null && nextDate
      ? t('billing.account.nextChargeValue', { amount: formatBrl(subscription.nextChargeAmount), date: nextDate })
      : t('billing.account.noNextCharge');
  const card = savedCard ?? subscription.card;

  /**
   * `PUT api/Billing/subscription/card`: the card of the next charges always changes; it only becomes
   * the saved card when `cardSaved` is true. `cardSaved: false` (e.g. the server cannot keep cards
   * right now) is not an error: the subscription card changed, so the message is shown as a warning.
   */
  const changeCard = async (creditCard: CreditCardInput, holder: CardHolderInput, saveCard: boolean) => {
    setSavingCard(true);
    setCardError(null);
    try {
      const result = await updateSubscriptionCard(creditCard, holder, saveCard);
      if (!result.sucesso) throw new Error(result.mensagem ?? t('billing.errors.genericText'));
      if (result.cardSaved === true && result.card) onSavedCardChange(result.card);
      onSubscriptionCardChange?.();
      toast.success(t('billing.account.cardChanged'));
      if (result.cardSaved === false) toast.warning(result.cardSavedMessage ?? t('billing.card.notSavedChange'));
      setCardModal(false);
    } catch (err) {
      setCardError(toBillingError(t, err).message);
    } finally {
      setSavingCard(false);
    }
  };

  const remove = async () => {
    const ok = await confirm({
      title: t('billing.account.removeCardTitle'),
      description: subscription.paymentMethod === 'credit_card' && !isFree
        ? t('billing.account.removeCardBodyRenewal')
        : t('billing.account.removeCardBody'),
      confirmLabel: t('billing.account.removeCardConfirm'),
      tone: 'danger',
    });
    if (!ok) return;
    setRemoving(true);
    try {
      const result = await removeSavedCard();
      if (!result.sucesso) throw new Error(result.mensagem ?? t('billing.errors.genericText'));
      onSavedCardChange(null);
      toast.success(t('billing.account.cardRemoved'));
    } catch (err) {
      toast.error(toBillingError(t, err).message);
    } finally {
      setRemoving(false);
    }
  };

  const saveProfile = async (next: BillingProfile) => {
    setSavingProfile(true);
    setProfileError(null);
    try {
      const result = await updateProfile(next);
      if (!result.sucesso) throw new Error(result.mensagem ?? t('billing.errors.genericText'));
      onProfileChange(result.profile);
      // Changing the CPF/CNPJ removes the saved card on the server.
      if (savedCard) onSavedCardChange(null);
      toast.success(t('billing.account.profileSaved'));
      setProfileModal(false);
    } catch (err) {
      setProfileError(toBillingError(t, err).message);
    } finally {
      setSavingProfile(false);
    }
  };

  return (
    <Card as="section" aria-labelledby="billing-details-title">
      <CardContent className="flex flex-col gap-4">
        <h2 id="billing-details-title" className="font-display text-xl font-semibold">{t('billing.account.billingTitle')}</h2>
        <dl>
          <Row label={t('billing.account.nextCharge')}>{nextCharge}</Row>
          {subscription.paymentMethod && !isFree && (
            <Row label={t('billing.account.paymentMethod')}>{paymentMethodLabel(t, subscription.paymentMethod)}</Row>
          )}
        </dl>
        {subscription.paymentMethod && subscription.paymentMethod !== 'credit_card' && !isFree && (
          <p className="text-sm text-muted-foreground">{t('billing.account.pixBoletoHint')}</p>
        )}

        <div className="flex flex-col gap-3 rounded-lg border border-border p-4" data-testid="saved-card">
          <h3 className="text-sm font-semibold">{t('billing.account.savedCardTitle')}</h3>
          {card ? (
            <div className="flex flex-wrap items-center justify-between gap-3">
              <p className="flex items-center gap-3">
                <CardBrandIcon brand={toCardBrand(card.brand)} className="size-8" />
                <span aria-hidden="true" className="font-semibold tabular-nums">{cardLabel(t, card)}</span>
                <span className="sr-only">{cardSrLabel(t, card)}</span>
              </p>
              <div className="flex flex-wrap gap-2">
                <Button variant="outline" size="sm" disabled={!paymentsEnabled} onClick={() => { setCardError(null); setCardModal(true); }}>
                  {t('billing.account.changeCard')}
                </Button>
                {savedCard && (
                  <Button variant="ghost" size="sm" loading={removing} onClick={() => { void remove(); }}>
                    {t('billing.account.removeCard')}
                  </Button>
                )}
              </div>
            </div>
          ) : (
            <p className="text-sm text-muted-foreground">{t('billing.account.noSavedCard')}</p>
          )}
          <p className="flex items-start gap-2 text-xs text-muted-foreground">
            <FontAwesomeIcon icon={faLock} aria-hidden="true" className="mt-0.5" />
            {t('billing.card.securityNote')}
          </p>
        </div>

        <div className="flex flex-wrap items-center justify-between gap-3" data-testid="payer-profile">
          <div>
            <h3 className="text-sm font-semibold">{t('billing.account.payerTitle')}</h3>
            <p className="text-sm text-muted-foreground">
              {profile ? `${profile.name} · ${profile.cpfCnpj}` : t('billing.account.noPayer')}
            </p>
          </div>
          {profile && (
            <Button variant="ghost" size="sm" onClick={() => { setProfileError(null); setProfileModal(true); }}>
              {t('billing.account.editPayer')}
            </Button>
          )}
        </div>
      </CardContent>

      <Modal open={cardModal} onOpenChange={setCardModal} title={t('billing.account.changeCardTitle')} size="md">
        {cardModal && (
          <CreditCardForm
            submitLabel={t('billing.account.changeCardSubmit')}
            payer={{ name: profile?.name ?? user?.name ?? '', email: user?.email ?? '', cpfCnpj: null }}
            submitting={savingCard}
            error={cardError ? <Alert variant="danger">{cardError}</Alert> : null}
            showSaveOption
            replacesCard={savedCard}
            onSubmit={(creditCard, holder, saveCard) => changeCard(creditCard, holder, saveCard)}
            idPrefix="change-card"
          />
        )}
      </Modal>

      <Modal open={profileModal} onOpenChange={setProfileModal} title={t('billing.account.editPayerTitle')} size="sm">
        {profileModal && (
          <PayerForm
            initialName={profile?.name ?? user?.name ?? ''}
            submitLabel={t('billing.save')}
            submitting={savingProfile}
            notice={savedCard ? <Alert variant="warning">{t('billing.account.cpfChangeRemovesCard')}</Alert> : null}
            error={profileError ? <Alert variant="danger">{profileError}</Alert> : null}
            onSubmit={saveProfile}
            idPrefix="edit-payer"
          />
        )}
      </Modal>
    </Card>
  );
};

export default BillingDetailsCard;
