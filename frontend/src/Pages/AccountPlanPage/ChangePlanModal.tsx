import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useNavigate } from 'react-router-dom';
import { toast } from 'sonner';
import type { PlanInfo, PlanKey, PlanPreviewInfo, SubscriptionInfo } from '../../types/billing';
import { useBilling } from '../../hooks/useBilling';
import { Alert, Badge, Button, Modal, Radio, RadioGroup, SkeletonText } from '../../Components/ui';
import { checkoutUrl, formatBrl, planName, planRank, planShortLine, priceOf } from '../../Components/billing/planFormat';
import { formatBillingDate } from '../../Components/billing/billingFormat';
import { toBillingError } from '../../Components/billing/billingErrors';

export interface ChangePlanModalProps {
  open: boolean;
  plans: PlanInfo[];
  subscription: SubscriptionInfo;
  paymentsEnabled: boolean;
  /** Plan preselected by `?change=` or by a usage tile ("Disponível a partir do …"). */
  initialPlan?: PlanKey | null;
  onClose: () => void;
  /** After a scheduled downgrade: reload the subscription. */
  onChanged: () => void;
}

/** Lines of the "over the new limit" warning (docs/design/pricing.md §3.6). */
const overLimitLines = (t: ReturnType<typeof useTranslation>['t'], subscription: SubscriptionInfo, target: PlanInfo): string[] => {
  const lines: string[] = [];
  const { usage } = subscription;
  if (target.limits.campaigns !== null && usage.campaigns > target.limits.campaigns) {
    lines.push(t('billing.change.overCampaigns', { count: usage.campaigns, max: target.limits.campaigns }));
  }
  if (target.limits.brands !== null && usage.brands > target.limits.brands) {
    lines.push(t('billing.change.overBrands', { count: usage.brands, max: target.limits.brands }));
  }
  if (!target.limits.team && usage.members > 0) {
    lines.push(t('billing.change.overTeam', { count: usage.members }));
  }
  return lines;
};

/**
 * "Trocar de plano" (docs/design/account-plan.md §4.8, `Modal lg`): the four plans (current one
 * disabled as reference), the preview (`GET api/Billing/plan/preview`), then upgrade → checkout,
 * downgrade/Free → scheduled (`PUT api/Billing/plan`; a 402 `payment_required` also goes to the checkout).
 */
export const ChangePlanModal = ({
  open, plans, subscription, paymentsEnabled, initialPlan = null, onClose, onChanged,
}: ChangePlanModalProps) => {
  const { t, i18n } = useTranslation();
  const navigate = useNavigate();
  const { previewPlan, changePlan } = useBilling();
  const current = subscription.planKey;
  const validInitial = initialPlan && initialPlan !== current && plans.some((plan) => plan.key === initialPlan) ? initialPlan : null;
  const [selected, setSelected] = useState<PlanKey | null>(validInitial);
  const [preview, setPreview] = useState<PlanPreviewInfo | null>(null);
  const [previewState, setPreviewState] = useState<'idle' | 'loading' | 'ready' | 'failed'>('idle');
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const initialRef = useRef<HTMLInputElement>(null);

  // Every opening starts from the preselected plan (or none).
  useEffect(() => {
    if (!open) return;
    setSelected(validInitial);
    setError(null);
  }, [open, validInitial]);

  useEffect(() => {
    if (!open || !selected) { setPreview(null); setPreviewState('idle'); return; }
    let active = true;
    setPreviewState('loading');
    setError(null);
    previewPlan(selected)
      .then((result) => {
        if (!active) return;
        setPreview(result.preview);
        setPreviewState(result.preview ? 'ready' : 'failed');
      })
      .catch(() => { if (active) { setPreview(null); setPreviewState('failed'); } });
    return () => { active = false; };
  }, [open, selected, previewPlan]);

  const target = selected ? plans.find((plan) => plan.key === selected) ?? null : null;
  const isUpgrade = preview ? preview.changeKind === 'upgrade' : target ? planRank(target.key) > planRank(current) : false;
  const effective = formatBillingDate(preview?.effectiveAt ?? subscription.planRenewsAt, i18n.language);
  const ready = Boolean(target && previewState === 'ready' && preview);
  const warnings = target && !isUpgrade ? overLimitLines(t, subscription, target) : [];
  const currentPrice = priceOf(plans, current);
  const currentPriceText = currentPrice !== null && currentPrice > 0
    ? t('billing.account.pricePerMonth', { price: formatBrl(currentPrice) })
    : t('billing.change.freeDescription');

  const schedule = async () => {
    if (!selected) return;
    setSubmitting(true);
    setError(null);
    try {
      const result = await changePlan(selected);
      if (!result.sucesso) throw new Error(result.mensagem ?? t('billing.errors.genericText'));
      toast.success(t('billing.change.scheduled', { plan: planName(t, selected), date: effective }));
      onChanged();
      onClose();
    } catch (err) {
      const view = toBillingError(t, err);
      // 402 `payment_required` (`requiresPayment`, `planKey`): the change needs a payment → checkout.
      if (view.kind === 'paymentRequired') { navigate(checkoutUrl(view.planKey ?? selected)); return; }
      setError(view.message);
    } finally {
      setSubmitting(false);
    }
  };

  const primaryAction = ready && target ? (
    isUpgrade ? (
      <Button variant="primary" disabled={!paymentsEnabled} onClick={() => navigate(checkoutUrl(target.key))}>
        {t('billing.change.continueToPayment')}
      </Button>
    ) : (
      <Button variant="primary" loading={submitting} onClick={() => { void schedule(); }}>
        {t('billing.change.schedule', { plan: planName(t, target.key) })}
      </Button>
    )
  ) : null;

  return (
    <Modal
      open={open}
      onOpenChange={(next) => { if (!next) onClose(); }}
      title={t('billing.change.title')}
      description={t('billing.change.subtitle', { plan: planName(t, current), price: currentPriceText })}
      size="lg"
      initialFocus={validInitial ? initialRef : undefined}
      preventClose={submitting}
      closeLabel={t('billing.change.close')}
      footer={(
        <>
          <Button variant="outline" onClick={onClose} disabled={submitting}>{t('billing.change.close')}</Button>
          {primaryAction}
        </>
      )}
    >
      <div className="flex flex-col gap-5">
        <RadioGroup legend={t('billing.change.legend')} hideLegend>
          <div className="grid gap-3 sm:grid-cols-2">
            {plans.map((plan) => {
              const isCurrent = plan.key === current;
              return (
                <Radio
                  key={plan.key}
                  ref={plan.key === validInitial ? initialRef : undefined}
                  name="change-plan"
                  value={plan.key}
                  variant="card"
                  disabled={isCurrent}
                  checked={selected === plan.key}
                  onChange={() => setSelected(plan.key)}
                  label={(
                    <span className="flex flex-wrap items-center gap-2">
                      <span className="font-semibold">{planName(t, plan.key, plan.name)}</span>
                      {isCurrent && <Badge variant="neutral">{t('billing.change.currentBadge')}</Badge>}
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
          {selected && previewState === 'loading' && (
            <div className="rounded-lg bg-surface-2 p-4"><SkeletonText lines={3} /></div>
          )}
          {selected && previewState === 'failed' && (
            <Alert variant="warning">{t('billing.change.previewFailed')}</Alert>
          )}

          {ready && target && preview && (
            <div className="flex flex-col gap-3 rounded-lg bg-surface-2 p-4" data-testid="change-preview">
              {isUpgrade ? (
                <>
                  <dl className="flex flex-col gap-2 text-sm">
                    <div className="flex items-baseline justify-between gap-4">
                      <dt>{t('billing.change.planMonthly', { plan: planName(t, target.key) })}</dt>
                      <dd className="font-semibold tabular-nums">{formatBrl(preview.listAmount)}</dd>
                    </div>
                    {preview.prorationCredit > 0 && (
                      <div className="flex items-baseline justify-between gap-4">
                        <dt>{t('billing.change.creditLine', { days: preview.prorationDays, plan: planName(t, current) })}</dt>
                        <dd className="font-semibold tabular-nums text-success">−{formatBrl(preview.prorationCredit)}</dd>
                      </div>
                    )}
                    <div className="flex items-baseline justify-between gap-4 border-t border-border pt-2">
                      <dt className="text-lg font-bold">{t('billing.change.totalToday')}</dt>
                      <dd className="font-display text-lg font-bold tabular-nums">{formatBrl(preview.totalAmount)}</dd>
                    </div>
                  </dl>
                  <p className="text-sm text-muted-foreground">
                    {t('billing.change.thenMonthly', {
                      next: formatBrl(preview.nextChargeAmount ?? target.price),
                      date: formatBillingDate(preview.nextChargeDate, i18n.language),
                    })}
                  </p>
                  {preview.minimumApplied && <p className="text-sm text-muted-foreground">{t('billing.checkout.minimumApplied')}</p>}
                  {!paymentsEnabled && <Alert variant="warning" title={t('billing.errors.unavailableTitle')}>{t('billing.errors.unavailableText')}</Alert>}
                </>
              ) : (
                <>
                  <p className="text-sm">
                    {t('billing.change.downgradeText', {
                      current: planName(t, current),
                      date: effective,
                      plan: planName(t, target.key),
                      price: target.price > 0 ? t('billing.account.pricePerMonth', { price: formatBrl(target.price) }) : t('billing.change.freeDescription'),
                    })}
                  </p>
                  {warnings.length > 0 && (
                    <Alert variant="warning" title={t('billing.change.overTitle')}>
                      <ul className="list-disc pl-5">{warnings.map((line) => <li key={line}>{line}</li>)}</ul>
                    </Alert>
                  )}
                </>
              )}
            </div>
          )}

          {error && <Alert variant="danger">{error}</Alert>}
        </div>
      </div>
    </Modal>
  );
};

export default ChangePlanModal;
