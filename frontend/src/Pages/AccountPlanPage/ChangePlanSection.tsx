import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useNavigate } from 'react-router-dom';
import { toast } from 'sonner';
import type { PlanInfo, PlanKey, PlanPreviewInfo, SubscriptionInfo } from '../../types/billing';
import { useBilling } from '../../hooks/useBilling';
import { Alert, Button, Card, CardContent, Radio, RadioGroup, SkeletonText } from '../../Components/ui';
import { checkoutUrl, formatBrl, planName, planRank } from '../../Components/billing/planFormat';
import { formatBillingDate } from '../../Components/billing/billingFormat';
import { toBillingError } from '../../Components/billing/billingErrors';

export interface ChangePlanSectionProps {
  plans: PlanInfo[];
  subscription: SubscriptionInfo;
  paymentsEnabled: boolean;
  /** Plan preselected by `?change=` (pricing table "Mudar para o …"). */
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
 * "Trocar de plano" (docs/design/pricing.md §3.6): choose a plan, see the preview
 * (`GET api/Billing/plan/preview`), then upgrade → checkout, downgrade/Free → scheduled
 * (`PUT api/Billing/plan`; a 402 `payment_required` race also goes to the checkout).
 */
export const ChangePlanSection = ({
  plans, subscription, paymentsEnabled, initialPlan = null, onClose, onChanged,
}: ChangePlanSectionProps) => {
  const { t, i18n } = useTranslation();
  const navigate = useNavigate();
  const { previewPlan, changePlan } = useBilling();
  const current = subscription.planKey;
  const options = plans.filter((plan) => plan.key !== current);
  const [selected, setSelected] = useState<PlanKey | null>(
    initialPlan && initialPlan !== current && options.some((plan) => plan.key === initialPlan) ? initialPlan : null,
  );
  const [preview, setPreview] = useState<PlanPreviewInfo | null>(null);
  const [previewState, setPreviewState] = useState<'idle' | 'loading' | 'ready' | 'failed'>('idle');
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const headingRef = useRef<HTMLHeadingElement>(null);

  useEffect(() => { headingRef.current?.focus(); }, []);

  useEffect(() => {
    if (!selected) { setPreview(null); setPreviewState('idle'); return; }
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
  }, [selected, previewPlan]);

  const target = selected ? plans.find((plan) => plan.key === selected) ?? null : null;
  const isUpgrade = preview ? preview.changeKind === 'upgrade' : target ? planRank(target.key) > planRank(current) : false;
  const effective = formatBillingDate(preview?.effectiveAt ?? subscription.planRenewsAt, i18n.language);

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

  const warnings = target && !isUpgrade ? overLimitLines(t, subscription, target) : [];

  return (
    <Card as="section" aria-labelledby="change-plan-title">
      <CardContent className="flex flex-col gap-5">
        <h2 id="change-plan-title" ref={headingRef} tabIndex={-1} className="font-display text-xl font-semibold outline-none">
          {t('billing.change.title')}
        </h2>

        <RadioGroup legend={t('billing.change.legend')} hideLegend>
          <div className="grid gap-3 sm:grid-cols-2">
            {options.map((plan) => (
              <Radio
                key={plan.key}
                name="change-plan"
                value={plan.key}
                variant="card"
                checked={selected === plan.key}
                onChange={() => setSelected(plan.key)}
                label={planName(t, plan.key, plan.name)}
                description={plan.price > 0 ? t('billing.account.pricePerMonth', { price: formatBrl(plan.price) }) : t('billing.change.freeDescription')}
              />
            ))}
          </div>
        </RadioGroup>

        {selected && previewState === 'loading' && <SkeletonText lines={2} />}
        {selected && previewState === 'failed' && (
          <Alert variant="warning">{t('billing.change.previewFailed')}</Alert>
        )}

        {target && previewState === 'ready' && preview && (
          <div className="flex flex-col gap-3" data-testid="change-preview">
            {isUpgrade ? (
              <>
                <p>
                  {t('billing.change.upgradeText', {
                    total: formatBrl(preview.totalAmount),
                    plan: planName(t, target.key),
                    next: formatBrl(preview.nextChargeAmount ?? target.price),
                    date: formatBillingDate(preview.nextChargeDate, i18n.language),
                  })}
                </p>
                {preview.prorationCredit > 0 && (
                  <p className="text-sm text-muted-foreground">
                    {t('billing.change.prorationText', { credit: formatBrl(preview.prorationCredit), days: preview.prorationDays })}
                  </p>
                )}
                {preview.minimumApplied && <p className="text-sm text-muted-foreground">{t('billing.checkout.minimumApplied')}</p>}
                {!paymentsEnabled && <Alert variant="warning" title={t('billing.errors.unavailableTitle')}>{t('billing.errors.unavailableText')}</Alert>}
                <div>
                  <Button variant="primary" disabled={!paymentsEnabled} onClick={() => navigate(checkoutUrl(target.key))}>
                    {t('billing.change.continueToPayment')}
                  </Button>
                </div>
              </>
            ) : (
              <>
                <p>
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
                {error && <Alert variant="danger">{error}</Alert>}
                <div>
                  <Button variant="primary" loading={submitting} onClick={() => { void schedule(); }}>
                    {t('billing.change.schedule', { plan: planName(t, target.key) })}
                  </Button>
                </div>
              </>
            )}
          </div>
        )}

        <div>
          <Button variant="ghost" onClick={onClose}>{t('billing.change.close')}</Button>
        </div>
      </CardContent>
    </Card>
  );
};

export default ChangePlanSection;
