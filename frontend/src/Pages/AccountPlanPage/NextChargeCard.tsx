import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faBolt, faCheck } from '@fortawesome/free-solid-svg-icons';
import type { PlanInfo, SubscriptionInfo } from '../../types/billing';
import { Alert, Badge, Button, Card, buttonClasses, cn } from '../../Components/ui';
import { CardBrandIcon } from '../../Components/billing/CardBrandIcon';
import { planFeatureItems } from '../../Components/billing/PlanFeatureList';
import { checkoutUrl, formatBrl, nextPlanKey, planName } from '../../Components/billing/planFormat';
import {
  canPayNextChargeEarly, cardLabel, cardSrLabel, formatBillingDate, paymentMethodLabel,
} from '../../Components/billing/billingFormat';
import { orderPaymentUrl } from './OrderHistory';
import { toCardBrand } from '../../Services/paymentRules';
import { badgeIcon, blockTitleClasses, eyebrowClasses, isOverdue, overdueDeadline } from './planPageUtils';

/** Placeholder replaced by the highlighted date (keeps the word order of each language). */
const DATE_MARK = '⁣';

const withStrongDate = (text: string, date: string) => {
  const [before, after = ''] = text.split(DATE_MARK);
  return (
    <>
      {before}
      <strong className="font-semibold text-foreground">{date}</strong>
      {after}
    </>
  );
};

export interface NextChargeCardProps {
  subscription: SubscriptionInfo;
  paymentsEnabled: boolean;
}

/** "Trocar cartão" page (feature 018): replaces the card change modal. */
export const CARD_CHANGE_URL = '/account/plan/card';

/**
 * "Próxima cobrança" (docs/design/account-plan.md §4.3): amount and date of the next charge and the
 * payment method of the subscription; overdue and canceled states; "Trocar cartão" only for card.
 */
export const NextChargeCard = ({ subscription, paymentsEnabled }: NextChargeCardProps) => {
  const { t, i18n } = useTranslation();
  const name = planName(t, subscription.planKey);
  const overdue = isOverdue(subscription);
  const canceled = subscription.cancelAtPeriodEnd && !overdue;
  const method = subscription.paymentMethod;
  const isCard = method === 'credit_card';
  const nextDate = formatBillingDate(subscription.nextDueDate, i18n.language);
  const amount = subscription.nextChargeAmount;
  const card = subscription.card;

  return (
    <Card
      as="section"
      aria-labelledby="next-charge-title"
      className={cn('flex flex-col gap-4 p-5 md:p-6 lg:col-span-5', overdue && 'border-2 border-danger')}
      data-testid="next-charge"
    >
      <div className="flex flex-col gap-1">
        <div className="flex flex-wrap items-center gap-2">
          <h2 id="next-charge-title" className={eyebrowClasses}>
            {overdue ? t('billing.account.openCharge') : t('billing.account.nextCharge')}
          </h2>
          {overdue && nextDate && (
            <Badge variant="danger" icon={badgeIcon('danger')}>{t('billing.account.dueOn', { date: nextDate })}</Badge>
          )}
        </div>
        {canceled ? (
          <>
            <p className="font-display text-3xl font-bold text-muted-foreground">{t('billing.account.noNextCharge')}</p>
            <p className="text-sm text-muted-foreground">
              {t('billing.account.noMoreCharges', { plan: name, date: formatBillingDate(subscription.planRenewsAt, i18n.language) })}
            </p>
          </>
        ) : amount !== null ? (
          <>
            <p className="font-display text-4xl font-bold tabular-nums">{formatBrl(amount)}</p>
            {overdue ? (
              <p className="text-sm text-muted-foreground">
                {withStrongDate(t('billing.account.payUntil', { date: DATE_MARK }), formatBillingDate(overdueDeadline(subscription), i18n.language))}
              </p>
            ) : nextDate ? (
              <p className="text-sm text-muted-foreground">
                {withStrongDate(t('billing.account.nextChargeOn', { date: DATE_MARK }), nextDate)}
              </p>
            ) : null}
            {subscription.scheduledPlanKey && !overdue && (
              <p className="text-sm text-muted-foreground">
                {t('billing.account.firstChargeOf', { plan: planName(t, subscription.scheduledPlanKey) })}
              </p>
            )}
          </>
        ) : (
          <p className="font-display text-3xl font-bold text-muted-foreground">{t('billing.account.noNextCharge')}</p>
        )}
      </div>

      {method && (
        <dl className="border-t border-border pt-4 text-sm">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <dt className="text-muted-foreground">{t('billing.account.paymentMethod')}</dt>
            <dd className="font-semibold">
              {isCard && card ? (
                <span className="inline-flex items-center gap-2">
                  <CardBrandIcon brand={toCardBrand(card.brand)} className="text-2xl" />
                  <span aria-hidden="true" className="tabular-nums">{cardLabel(t, card)}</span>
                  <span className="sr-only">{cardSrLabel(t, card)}</span>
                </span>
              ) : (
                paymentMethodLabel(t, method)
              )}
            </dd>
          </div>
        </dl>
      )}
      {method && !isCard && !canceled && (
        <p className="text-sm text-muted-foreground">{t(`billing.account.sentByEmail.${method}`)}</p>
      )}

      {!overdue && canPayNextChargeEarly(subscription) && subscription.nextChargeOrderId !== null && (
        <div className="mt-auto flex flex-col gap-2 sm:flex-row">
          <Link
            to={orderPaymentUrl(subscription.nextChargeOrderId)}
            className={buttonClasses({ variant: 'outline', size: 'sm' })}
          >
            {t('billing.history.payEarly')}
          </Link>
        </div>
      )}

      {isCard && !canceled && (
        <div className="mt-auto flex flex-col gap-2 sm:flex-row">
          {paymentsEnabled ? (
            <Link to={CARD_CHANGE_URL} className={buttonClasses({ variant: 'outline', size: 'sm' })}>
              {t('billing.account.changeCard')}
            </Link>
          ) : (
            <Button variant="outline" size="sm" disabled>{t('billing.account.changeCard')}</Button>
          )}
        </div>
      )}
    </Card>
  );
};

export interface UpgradeCardProps {
  subscription: SubscriptionInfo;
  plans: PlanInfo[];
  paymentsEnabled: boolean;
}

/** Free plan, slot of the next charge (docs/design/account-plan.md §4.3): what the next plan adds. */
export const UpgradeCard = ({ subscription, plans, paymentsEnabled }: UpgradeCardProps) => {
  const { t } = useTranslation();
  const nextKey = nextPlanKey(subscription.planKey);
  const target = nextKey ? plans.find((plan) => plan.key === nextKey) ?? null : null;
  if (!target) return null;
  const currentItems = planFeatureItems(t, subscription.limits);
  const improvements = planFeatureItems(t, target.limits).filter((item) => {
    const before = currentItems.find((other) => other.key === item.key);
    return item.included && (!before || before.text !== item.text);
  });
  const name = planName(t, target.key, target.name);
  const cta = t('billing.account.upsell.cta', { plan: name });

  return (
    <Card as="section" aria-labelledby="upgrade-title" className="flex flex-col gap-4 p-5 md:p-6 lg:col-span-5" data-testid="upgrade-card">
      <div className="flex items-start gap-3">
        <span className="grid size-11 shrink-0 place-items-center rounded-full bg-accent-subtle text-accent-foreground" aria-hidden="true">
          <FontAwesomeIcon icon={faBolt} />
        </span>
        <div className="flex flex-col gap-1">
          <h2 id="upgrade-title" className={blockTitleClasses}>{t('billing.account.upsell.title')}</h2>
          <p className="text-sm text-muted-foreground tabular-nums">
            {t('billing.account.upsell.lead', { plan: name, price: formatBrl(target.price) })}
          </p>
        </div>
      </div>
      <ul className="flex flex-col gap-2 text-sm">
        {improvements.map((item) => (
          <li key={item.key} className="flex gap-2">
            <FontAwesomeIcon icon={faCheck} aria-hidden="true" className="mt-0.5 size-4 shrink-0 text-success" />
            {item.text}
          </li>
        ))}
      </ul>
      <p className="text-sm text-muted-foreground">{t('billing.account.upsell.note')}</p>
      {!paymentsEnabled && (
        <Alert variant="warning" title={t('billing.errors.unavailableTitle')}>{t('billing.errors.unavailableText')}</Alert>
      )}
      <div className="mt-auto flex flex-col sm:flex-row">
        {paymentsEnabled ? (
          <Link to={checkoutUrl(target.key)} className={buttonClasses({ variant: 'outline' })}>{cta}</Link>
        ) : (
          <Button variant="outline" disabled>{cta}</Button>
        )}
      </div>
    </Card>
  );
};

export default NextChargeCard;
