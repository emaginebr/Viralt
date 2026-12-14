import { useEffect, useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import type { BillingProfile, SavedCardInfo } from '../../types/billing';
import { useBilling } from '../../hooks/useBilling';
import { useAuth } from '../../hooks/useAuth';
import { Alert, Button, SkeletonCard } from '../../Components/ui';
import { ActionPageShell } from '../../Components/billing/ActionPageShell';
import { WizardPanel } from '../../Components/billing/WizardPanel';
import { PayerForm } from '../../Components/billing/PayerForm';
import { ACCOUNT_PLAN_URL } from '../../Components/billing/OrderPaymentView';
import { toBillingError } from '../../Components/billing/billingErrors';

/** Only internal panel paths are accepted as `return` (no open redirect). */
export const safeReturnPath = (value: string | null): string =>
  (value && value.startsWith('/account/plan') && !value.startsWith('//') ? value : ACCOUNT_PLAN_URL);

/**
 * `/account/plan/payer?return=` (feature 018 T023, docs/design/payment-wizard.md §7): edit the
 * billing details (`PUT api/Billing/profile`) on its own page; replaces the payer modal.
 */
const PayerEditPage = () => {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const { user } = useAuth();
  const { getProfile, getSavedCard, updateProfile } = useBilling();
  const returnTo = safeReturnPath(searchParams.get('return'));

  const [profile, setProfile] = useState<BillingProfile | null>(null);
  const [savedCard, setSavedCard] = useState<SavedCardInfo | null>(null);
  const [state, setState] = useState<'loading' | 'ready' | 'failed'>('loading');
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);

  useEffect(() => {
    let active = true;
    setState('loading');
    Promise.all([getProfile(), getSavedCard().catch((): { card: SavedCardInfo | null } => ({ card: null }))])
      .then(([profileResult, cardResult]) => {
        if (!active) return;
        setProfile(profileResult.profile);
        setSavedCard(cardResult.card);
        setState('ready');
      })
      .catch(() => { if (active) setState('failed'); });
    return () => { active = false; };
  }, [getProfile, getSavedCard, reloadKey]);

  const save = async (next: BillingProfile): Promise<void> => {
    setSaving(true);
    setError(null);
    try {
      const result = await updateProfile(next);
      if (!result.sucesso) throw new Error(result.mensagem ?? t('billing.errors.genericText'));
      toast.success(t('billing.wizard.payerPage.saved'));
      navigate(returnTo);
    } catch (err) {
      setError(toBillingError(t, err).message);
    } finally {
      setSaving(false);
    }
  };

  const title = t('billing.wizard.payerPage.title');

  return (
    <ActionPageShell title={title} narrow>
      {state === 'loading' && <SkeletonCard />}
      {state === 'failed' && (
        <Alert
          variant="danger"
          title={t('billing.checkout.loadFailedTitle')}
          action={<Button variant="outline" size="sm" onClick={() => setReloadKey((key) => key + 1)}>{t('billing.tryAgain')}</Button>}
        />
      )}
      {state === 'ready' && (
        <WizardPanel title={title} description={t('billing.wizard.payer.desc')} data-testid="payer-edit">
          <PayerForm
            initialName={profile?.name ?? user?.name ?? ''}
            submitLabel={t('billing.wizard.payerPage.save')}
            submitting={saving}
            notice={savedCard ? <Alert variant="warning">{t('billing.account.cpfChangeRemovesCard')}</Alert> : null}
            error={error ? <Alert variant="danger">{error}</Alert> : null}
            onSubmit={save}
            secondaryAction={(
              <Button variant="ghost" onClick={() => navigate(returnTo)}>{t('billing.wizard.actions.back')}</Button>
            )}
            idPrefix="edit-payer"
          />
        </WizardPanel>
      )}
    </ActionPageShell>
  );
};

export default PayerEditPage;
