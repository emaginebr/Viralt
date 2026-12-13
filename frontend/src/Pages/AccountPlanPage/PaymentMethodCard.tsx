import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faCreditCard, faLock, faPen } from '@fortawesome/free-solid-svg-icons';
import type { BillingProfile, SavedCardInfo, SubscriptionInfo } from '../../types/billing';
import { useBilling } from '../../hooks/useBilling';
import { useAuth } from '../../hooks/useAuth';
import { Alert, Button, Card, Modal, useConfirm } from '../../Components/ui';
import { PayerForm } from '../../Components/billing/PayerForm';
import { CardBrandIcon } from '../../Components/billing/CardBrandIcon';
import { cardLabel, cardSrLabel } from '../../Components/billing/billingFormat';
import { toBillingError } from '../../Components/billing/billingErrors';
import { toCardBrand } from '../../Services/paymentRules';
import { blockTitleClasses } from './planPageUtils';

export interface PaymentMethodCardProps {
  subscription: SubscriptionInfo;
  savedCard: SavedCardInfo | null;
  profile: BillingProfile | null;
  paymentsEnabled: boolean;
  onSavedCardChange: (card: SavedCardInfo | null) => void;
  onProfileChange: (profile: BillingProfile | null) => void;
  /** Opens the shared "Trocar cartão" modal. */
  onChangeCard: () => void;
}

/**
 * "Pagamento" (docs/design/account-plan.md §4.5): saved card (change only for a subscription paid by
 * card, remove with confirmation) and the billing details (payer) with their edit modal.
 */
export const PaymentMethodCard = ({
  subscription, savedCard, profile, paymentsEnabled, onSavedCardChange, onProfileChange, onChangeCard,
}: PaymentMethodCardProps) => {
  const { t } = useTranslation();
  const confirm = useConfirm();
  const { user } = useAuth();
  const { removeSavedCard, updateProfile } = useBilling();
  const [profileModal, setProfileModal] = useState(false);
  const [profileError, setProfileError] = useState<string | null>(null);
  const [savingProfile, setSavingProfile] = useState(false);
  const [removing, setRemoving] = useState(false);

  const isFree = subscription.planKey === 'free';
  const paysByCard = subscription.paymentMethod === 'credit_card' && !isFree;
  const card = savedCard ?? subscription.card;

  const remove = async () => {
    const ok = await confirm({
      title: t('billing.account.removeCardTitle'),
      description: paysByCard ? t('billing.account.removeCardBodyRenewal') : t('billing.account.removeCardBody'),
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
                {paysByCard && (
                  <Button variant="outline" size="sm" disabled={!paymentsEnabled} onClick={onChangeCard}>
                    {t('billing.account.changeCardShort')}
                    <span className="sr-only"> {cardSrLabel(t, card)}</span>
                  </Button>
                )}
                {savedCard && (
                  <Button variant="ghost" size="sm" loading={removing} onClick={() => { void remove(); }}>
                    {t('billing.account.removeCard')}
                  </Button>
                )}
              </div>
            </div>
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
          <Button
            variant="ghost"
            size="sm"
            leftIcon={<FontAwesomeIcon icon={faPen} aria-hidden="true" />}
            onClick={() => { setProfileError(null); setProfileModal(true); }}
          >
            {t('billing.account.editPayer')}
          </Button>
        )}
      </div>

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

export default PaymentMethodCard;
