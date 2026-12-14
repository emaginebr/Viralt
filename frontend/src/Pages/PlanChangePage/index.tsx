import { useEffect, useState } from 'react';
import { Navigate, useNavigate, useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { PLAN_KEYS, type PlanInfo, type PlanKey, type PlanPreviewInfo, type SubscriptionInfo } from '../../types/billing';
import { useBilling } from '../../hooks/useBilling';
import { Alert, Badge, Button, Radio, RadioGroup, SkeletonCard, SkeletonText } from '../../Components/ui';
import { ActionPageShell } from '../../Components/billing/ActionPageShell';
import { WizardActions, WizardPanel } from '../../Components/billing/WizardPanel';
import { ACCOUNT_PLAN_URL } from '../../Components/billing/OrderPaymentView';
import { PlanChangeLists, planDiff } from '../../Components/billing/PlanChangeLists';
import { checkoutUrl, formatBrl, planName, planRank, planShortLine } from '../../Components/billing/planFormat';
import { formatBillingDate } from '../../Components/billing/billingFormat';
import { toBillingError } from '../../Components/billing/billingErrors';

const toPlanKey = (value: string | null): PlanKey | null =>
  (value && (PLAN_KEYS as readonly string[]).includes(value) ? (value as PlanKey) : null);

type Translate = ReturnType<typeof useTranslation>['t'];

/** Lines of the "over the new limit" warning (docs/design/pricing.md §3.6). */
const overLimitLines = (t: Translate, subscription: SubscriptionInfo, target: PlanInfo): string[] => {
  const lines: string[] = [];
  const { usage } = subscription;
  if (target.limits.campaigns !== null && usage.campaigns > target.limits.campaigns) {
    lines.push(t('billing.change.overCampaigns', { count: usage.campaigns, max: target.limits.campaigns }));
  }
  if (target.limits.brands !== null && usage.brands > target.limits.brands) {
    lines.push(t('billing.change.overBrands', { count: usage.brands, max: target.limits.brands }));
  }
  if (!target.limits.team && usage.members > 0) lines.push(t('billing.change.overTeam', { count: usage.members }));
  return lines;
};

/**
 * `/account/plan/change?plan=&step=confirm` (feature 018 T021, docs/design/payment-wizard.md §8):
 * plan choice with preview, upgrade → checkout wizard, downgrade/Free → confirmation step on the
 * same page (`PUT api/Billing/plan`), undo of a scheduled change. Replaces `ChangePlanModal`.
 */
const PlanChangePage = () => {
  const { t, i18n } = useTranslation();
  const navigate = useNavigate();
  const [searchParams, setSearchParams] = useSearchParams();
  const { plans, payments, subscription, subscriptionState, loadPlans, loadSubscription, previewPlan, changePlan } = useBilling();
  const selected = toPlanKey(searchParams.get('plan'));
  const confirmStep = searchParams.get('step') === 'confirm';

  const [preview, setPreview] = useState<PlanPreviewInfo | null>(null);
  const [previewState, setPreviewState] = useState<'idle' | 'loading' | 'ready' | 'failed'>('idle');
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    void loadPlans();
    void loadSubscription();
  }, [loadPlans, loadSubscription]);

  const current = subscription?.planKey ?? null;

  useEffect(() => {
    if (!selected || !current || selected === current) { setPreview(null); setPreviewState('idle'); return undefined; }
    let active = true;
    setPreviewState('loading');
    previewPlan(selected)
      .then((result) => {
        if (!active) return;
        setPreview(result.preview);
        setPreviewState(result.preview ? 'ready' : 'failed');
      })
      .catch(() => { if (active) { setPreview(null); setPreviewState('failed'); } });
    return () => { active = false; };
  }, [selected, current, previewPlan]);

  const title = confirmStep && selected
    ? t('billing.wizard.change.confirmTitle', { plan: planName(t, selected) })
    : t('billing.wizard.change.title');

  if (!subscription) {
    return (
      <ActionPageShell title={title}>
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

  const target = selected ? plans.find((plan) => plan.key === selected) ?? null : null;
  const currentPlan = plans.find((plan) => plan.key === subscription.planKey) ?? null;
  const isUpgrade = target ? (preview ? preview.changeKind === 'upgrade' : planRank(target.key) > planRank(subscription.planKey)) : false;
  const effective = formatBillingDate(preview?.effectiveAt ?? subscription.planRenewsAt, i18n.language);

  // The confirmation step only exists for a downgrade (or Free) to another plan.
  if (confirmStep && (!target || target.key === subscription.planKey || planRank(target.key) > planRank(subscription.planKey))) {
    return <Navigate to={selected && selected !== subscription.planKey ? `/account/plan/change?plan=${selected}` : '/account/plan/change'} replace />;
  }

  const select = (key: PlanKey) => {
    setError(null);
    setSearchParams({ plan: key }, { replace: true });
  };

  const onContinue = () => {
    if (!target) return;
    if (isUpgrade) navigate(checkoutUrl(target.key));
    else setSearchParams({ plan: target.key, step: 'confirm' });
  };

  const apply = async (key: PlanKey, done: string) => {
    setSaving(true);
    setError(null);
    try {
      const result = await changePlan(key);
      if (!result.sucesso) throw new Error(result.mensagem ?? t('billing.errors.genericText'));
      toast.success(done);
      void loadSubscription();
      navigate(ACCOUNT_PLAN_URL);
    } catch (err) {
      const view = toBillingError(t, err);
      // 402 `payment_required`: the change needs a payment → checkout wizard.
      if (view.kind === 'paymentRequired') { navigate(checkoutUrl(view.planKey ?? key)); return; }
      setError(view.message);
    } finally {
      setSaving(false);
    }
  };

  const scheduled = subscription.scheduledPlanKey ?? (subscription.cancelAtPeriodEnd ? 'free' : null);
  const scheduledAlert = scheduled && scheduled !== subscription.planKey && (
    <Alert
      variant="info"
      title={t('billing.wizard.change.scheduled', {
        plan: planName(t, scheduled),
        date: formatBillingDate(subscription.planRenewsAt, i18n.language),
      })}
      action={(
        <Button variant="outline" size="sm" loading={saving} onClick={() => { void apply(subscription.planKey, t('billing.account.kept')); }}>
          {t('billing.wizard.change.undo')}
        </Button>
      )}
    />
  );

  if (confirmStep && target) {
    const diff = planDiff(t, currentPlan?.limits ?? subscription.limits, target.limits);
    const warnings = overLimitLines(t, subscription, target);
    return (
      <ActionPageShell title={title} narrow>
        <WizardPanel
          title={title}
          data-testid="plan-change-confirm"
          footer={(
            <WizardActions
              back={() => setSearchParams({ plan: target.key })}
              next={() => { void apply(target.key, t('billing.wizard.change.done', { date: effective })); }}
              nextLabel={t('billing.wizard.change.confirm')}
              loading={saving}
            />
          )}
        >
          {error && <Alert variant="danger">{error}</Alert>}
          <Alert variant="warning">
            {t('billing.wizard.change.confirmAlert', { date: effective, current: planName(t, subscription.planKey) })}
          </Alert>
          <PlanChangeLists lost={diff.lost} kept={diff.kept} />
          {warnings.length > 0 && (
            <Alert variant="warning" title={t('billing.change.overTitle')}>
              <ul className="list-disc pl-5">{warnings.map((line) => <li key={line}>{line}</li>)}</ul>
            </Alert>
          )}
          <Alert variant="info">{t('billing.wizard.change.nothingDeleted')}</Alert>
        </WizardPanel>
      </ActionPageShell>
    );
  }

  const ready = previewState === 'ready' && target && preview;
  return (
    <ActionPageShell title={title}>
      {scheduledAlert}
      <WizardPanel
        title={t('billing.wizard.change.title')}
        data-testid="plan-change"
        footer={(
          <WizardActions
            next={onContinue}
            nextDisabled={!target || target.key === subscription.planKey || (isUpgrade && !payments.enabled)}
          />
        )}
      >
        {error && <Alert variant="danger">{error}</Alert>}
        <RadioGroup legend={t('billing.wizard.change.legend')} hideLegend>
          <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
            {plans.map((plan) => {
              const isCurrent = plan.key === subscription.planKey;
              return (
                <Radio
                  key={plan.key}
                  name="change-plan"
                  value={plan.key}
                  variant="card"
                  disabled={isCurrent}
                  checked={selected === plan.key}
                  onChange={() => select(plan.key)}
                  label={(
                    <span className="flex flex-wrap items-center gap-2">
                      <span className="font-semibold">{planName(t, plan.key, plan.name)}</span>
                      {isCurrent && <Badge variant="primary">{t('billing.wizard.change.current')}</Badge>}
                    </span>
                  )}
                  description={(
                    <>
                      <span className="block font-semibold tabular-nums text-foreground">
                        {plan.price > 0 ? t('billing.account.pricePerMonth', { price: formatBrl(plan.price) }) : t('billing.change.freeDescription')}
                      </span>
                      <span className="block">{planShortLine(t, plan.limits)}</span>
                    </>
                  )}
                />
              );
            })}
          </div>
        </RadioGroup>

        <div aria-live="polite" className="flex flex-col gap-3">
          {selected && previewState === 'loading' && <div className="rounded-lg bg-surface-2 p-4"><SkeletonText lines={3} /></div>}
          {selected && previewState === 'failed' && <Alert variant="warning">{t('billing.change.previewFailed')}</Alert>}
          {ready && (
            <div className="flex flex-col gap-3 rounded-lg bg-surface-2 p-4" data-testid="change-preview">
              {isUpgrade ? (
                <>
                  <dl className="flex flex-col gap-2 text-sm">
                    {preview.prorationCredit > 0 && (
                      <div className="flex items-baseline justify-between gap-4">
                        <dt>{t('billing.change.creditLine', { days: preview.prorationDays, plan: planName(t, subscription.planKey) })}</dt>
                        <dd className="font-semibold tabular-nums text-success">−{formatBrl(preview.prorationCredit)}</dd>
                      </div>
                    )}
                    <div className="flex items-baseline justify-between gap-4">
                      <dt className="font-semibold">{t('billing.wizard.change.preview.today')}</dt>
                      <dd className="font-display text-lg font-bold tabular-nums">{formatBrl(preview.totalAmount)}</dd>
                    </div>
                    <div className="flex items-baseline justify-between gap-4">
                      <dt>{t('billing.wizard.change.preview.from', { date: formatBillingDate(preview.nextChargeDate, i18n.language) })}</dt>
                      <dd className="tabular-nums">{formatBrl(preview.nextChargeAmount ?? target.price)}</dd>
                    </div>
                  </dl>
                  {!payments.enabled && <Alert variant="warning" title={t('billing.errors.unavailableTitle')}>{t('billing.errors.unavailableText')}</Alert>}
                </>
              ) : (
                <p className="text-sm">
                  {t('billing.change.downgradeText', {
                    current: planName(t, subscription.planKey),
                    date: effective,
                    plan: planName(t, target.key),
                    price: target.price > 0 ? t('billing.account.pricePerMonth', { price: formatBrl(target.price) }) : t('billing.change.freeDescription'),
                  })}
                </p>
              )}
            </div>
          )}
        </div>
      </WizardPanel>
    </ActionPageShell>
  );
};

export default PlanChangePage;
