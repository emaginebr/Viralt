import { useEffect, useRef, useState } from 'react';
import { Link, Navigate, useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faCircleCheck } from '@fortawesome/free-solid-svg-icons';
import type { BillingProfile, CardHolderInput, CreditCardInput, SavedCardInfo } from '../../types/billing';
import { useBilling } from '../../hooks/useBilling';
import { useAuth } from '../../hooks/useAuth';
import { Alert, Button, Card, SkeletonCard } from '../../Components/ui';
import { ActionPageShell } from '../../Components/billing/ActionPageShell';
import { WizardPanel } from '../../Components/billing/WizardPanel';
import { CreditCardForm } from '../../Components/billing/CreditCardForm';
import { ACCOUNT_PLAN_URL } from '../../Components/billing/OrderPaymentView';
import { cardLabel } from '../../Components/billing/billingFormat';
import { toBillingError } from '../../Components/billing/billingErrors';
import { CheckoutStepper } from '../CheckoutPage/CheckoutStepper';

const CARD_STEPS = ['card', 'done'] as const;

/**
 * `/account/plan/card?step=card|done` (feature 018 T022, docs/design/payment-wizard.md §9): two-step
 * card change of a subscription paid by card (`PUT api/Billing/subscription/card`). Card data lives
 * only in `CreditCardForm`; the URL carries just the step. Replaces `ChangeCardModal`.
 */
const CardChangePage = () => {
  const { t } = useTranslation();
  const { user } = useAuth();
  const [searchParams, setSearchParams] = useSearchParams();
  const { subscription, subscriptionState, loadSubscription, getProfile, getSavedCard, updateSubscriptionCard } = useBilling();
  const step = searchParams.get('step') === 'done' ? 'done' : 'card';

  const [profile, setProfile] = useState<BillingProfile | null>(null);
  const [savedCard, setSavedCard] = useState<SavedCardInfo | null>(null);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  /** Card label after the change (memory only: a reload of `done` goes back to "Meu plano"). */
  const [newCard, setNewCard] = useState<string | null>(null);
  const headingRef = useRef<HTMLHeadingElement>(null);

  useEffect(() => { void loadSubscription(); }, [loadSubscription]);

  useEffect(() => {
    let active = true;
    getProfile().then((result) => { if (active) setProfile(result.profile); }).catch((): void => undefined);
    getSavedCard().then((result) => { if (active) setSavedCard(result.card); }).catch((): void => undefined);
    return () => { active = false; };
  }, [getProfile, getSavedCard]);

  useEffect(() => { if (step === 'done') headingRef.current?.focus(); }, [step]);

  const title = t('billing.wizard.card.title');

  if (step === 'done' && !newCard) return <Navigate to={ACCOUNT_PLAN_URL} replace />;

  if (!subscription) {
    return (
      <ActionPageShell title={title} narrow>
        {subscriptionState === 'failed' ? (
          <Alert
            variant="danger"
            title={t('billing.account.loadFailed')}
            action={<Button variant="outline" size="sm" onClick={() => { void loadSubscription(); }}>{t('billing.tryAgain')}</Button>}
          />
        ) : <SkeletonCard />}
      </ActionPageShell>
    );
  }

  const supported = subscription.planKey !== 'free' && subscription.paymentMethod === 'credit_card';
  const replaces = subscription.card ?? savedCard;

  const changeCard = async (creditCard: CreditCardInput, holder: CardHolderInput): Promise<void> => {
    setSaving(true);
    setError(null);
    try {
      const result = await updateSubscriptionCard(creditCard, holder, true);
      if (!result.sucesso) throw new Error(result.mensagem ?? t('billing.errors.genericText'));
      if (result.cardSaved === false) toast.warning(result.cardSavedMessage ?? t('billing.card.notSavedChange'));
      setNewCard(result.card ? cardLabel(t, result.card) : t('billing.wizard.method.card'));
      void loadSubscription();
      setSearchParams({ step: 'done' });
    } catch (err) {
      setError(toBillingError(t, err).message);
    } finally {
      setSaving(false);
    }
  };

  return (
    <ActionPageShell title={title} narrow>
      <CheckoutStepper steps={CARD_STEPS} current={step} />
      {!supported ? (
        <Alert variant="info" title={t('billing.wizard.card.unavailable')}>
          <Link to={ACCOUNT_PLAN_URL} className="font-semibold underline">{t('billing.wizard.back.plan')}</Link>
        </Alert>
      ) : step === 'card' ? (
        <WizardPanel
          title={title}
          description={replaces ? t('billing.wizard.card.replaces', { card: cardLabel(t, replaces) }) : undefined}
          data-testid="card-change"
        >
          <CreditCardForm
            submitLabel={t('billing.wizard.card.save')}
            payer={{ name: profile?.name ?? user?.name ?? '', email: user?.email ?? '', cpfCnpj: null }}
            submitting={saving}
            error={error ? <Alert variant="danger">{error}</Alert> : null}
            onSubmit={(creditCard, holder) => changeCard(creditCard, holder)}
            idPrefix="change-card"
          />
        </WizardPanel>
      ) : (
        <Card as="section" aria-labelledby="card-done-title" className="flex flex-col items-center gap-4 p-6 text-center" data-testid="card-done">
          <span className="grid size-16 place-items-center rounded-full bg-success-subtle">
            <FontAwesomeIcon icon={faCircleCheck} aria-hidden="true" className="text-3xl text-success" />
          </span>
          <h2 id="card-done-title" ref={headingRef} tabIndex={-1} className="font-display text-2xl font-bold outline-none">
            {t('billing.wizard.card.doneTitle')}
          </h2>
          <p role="status">{t('billing.wizard.card.doneText', { card: newCard })}</p>
          <Button asChild variant="primary">
            <Link to={ACCOUNT_PLAN_URL} onClick={() => toast.success(t('billing.account.cardChanged'))}>{t('billing.wizard.back.plan')}</Link>
          </Button>
        </Card>
      )}
    </ActionPageShell>
  );
};

export default CardChangePage;
