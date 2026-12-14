import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faArrowDownWideShort,
  faArrowRightArrowLeft,
  faCheck,
  faFlagCheckered,
  faMinus,
  faHourglassHalf,
  faRocket,
  faRotate,
  type IconDefinition,
} from '@fortawesome/free-solid-svg-icons';
import type { SubscriptionInfo } from '../../types/billing';
import { Badge, Button, Card, buttonClasses, cn } from '../../Components/ui';
import { planFeatureItems } from '../../Components/billing/PlanFeatureList';
import { formatBrl, planName } from '../../Components/billing/planFormat';
import { cardLabel, formatBillingDate, subscriptionBadge } from '../../Components/billing/billingFormat';
import { badgeIcon, calendarDaysUntil, eyebrowClasses, isOverdue, overdueDeadline } from './planPageUtils';

export interface PlanHeroCardProps {
  subscription: SubscriptionInfo;
  /** Monthly price of the current plan (null when the catalog is unknown). */
  price: number | null;
  /** "Manter assinatura" / "Desfazer troca" in progress. */
  keeping?: boolean;
  /** Undo of a scheduled change/cancellation (reversible, no confirmation). */
  onKeep: () => void;
}

/** Plan change page (feature 018): replaces the plan change modal. */
export const PLAN_CHANGE_URL = '/account/plan/change';

type Tone = 'primary' | 'info' | 'warning' | 'danger';

const TONE_CLASSES: Record<Tone, string> = {
  primary: 'bg-primary-subtle text-primary',
  info: 'bg-info-subtle text-info',
  warning: 'bg-warning-subtle text-warning',
  danger: 'bg-danger-subtle text-danger',
};

interface TimelineEnd {
  tone: Tone;
  icon: IconDefinition;
  title: string;
  text: string;
  action?: string;
}

/**
 * "Seu plano" (docs/design/account-plan.md §4.2): name, status badge, price and the timeline — the
 * only place that describes what happens next (renewal, scheduled change, cancellation, overdue).
 */
export const PlanHeroCard = ({ subscription, price, keeping = false, onKeep }: PlanHeroCardProps) => {
  const { t, i18n } = useTranslation();
  const name = planName(t, subscription.planKey);
  const isFree = subscription.planKey === 'free';
  const badge = subscriptionBadge(subscription);
  const renews = formatBillingDate(subscription.planRenewsAt, i18n.language);

  const timelineEnd = ((): TimelineEnd | null => {
    if (isFree) return null;
    if (isOverdue(subscription)) {
      return {
        tone: 'danger',
        icon: faHourglassHalf,
        title: t('billing.account.timeline.overdueTitle', { date: formatBillingDate(overdueDeadline(subscription), i18n.language) }),
        text: t('billing.account.timeline.overdueText'),
      };
    }
    if (subscription.cancelAtPeriodEnd) {
      return {
        tone: 'warning',
        icon: faFlagCheckered,
        title: t('billing.account.timeline.canceledTitle', { date: renews }),
        text: t('billing.account.timeline.canceledText'),
        action: t('billing.account.alerts.keep'),
      };
    }
    if (subscription.scheduledPlanKey) {
      return {
        tone: 'info',
        icon: faArrowDownWideShort,
        title: t('billing.account.alerts.scheduledTitle', { plan: planName(t, subscription.scheduledPlanKey), date: renews }),
        text: t('billing.account.timeline.scheduledText', { plan: name }),
        action: t('billing.account.timeline.undo'),
      };
    }
    if (!renews) return null;
    let text = t('billing.account.timeline.renewsEmail');
    if (subscription.paymentMethod === 'credit_card') {
      const amount = subscription.nextChargeAmount ?? price;
      const parts = [
        amount !== null && subscription.card
          ? t('billing.account.timeline.renewsCard', { amount: formatBrl(amount), card: cardLabel(t, subscription.card) })
          : null,
      ];
      const days = calendarDaysUntil(subscription.planRenewsAt);
      if (days > 0) parts.push(t('billing.account.timeline.daysLeft', { count: days }));
      text = parts.filter(Boolean).join(' ');
    }
    return {
      tone: 'primary',
      icon: faRotate,
      title: t('billing.account.timeline.renews', { date: renews }),
      text,
    };
  })();

  return (
    <Card as="section" aria-labelledby="plan-hero-title" className="flex flex-col overflow-hidden lg:col-span-7">
      <div className="h-1 w-full bg-brand-gradient" aria-hidden="true" />
      <div className="flex flex-1 flex-col gap-5 p-5 md:p-6">
        <div className="flex flex-col gap-1">
          <p className={eyebrowClasses} aria-hidden="true">{t('billing.account.currentPlan')}</p>
          <div className="flex flex-wrap items-center gap-3">
            <h2 id="plan-hero-title" className="font-display text-4xl font-bold leading-tight">
              <span className="sr-only">{t('billing.account.planSrPrefix')} </span>
              {name}
            </h2>
            {badge && (
              <Badge variant={badge.variant} icon={badgeIcon(badge.variant)}>{t(`billing.account.status.${badge.key}`)}</Badge>
            )}
          </div>
          <p className="tabular-nums text-muted-foreground">
            {isFree ? (
              <>
                <span className="font-display text-2xl font-semibold text-foreground">{t('billing.account.freePrice')}</span>
                {' · '}{t('billing.account.freeCycle')}
              </>
            ) : price !== null ? (
              <>
                <span className="font-display text-2xl font-semibold text-foreground">{formatBrl(price)}</span>
                <span aria-hidden="true">{t('plans.perMonth')}</span>
                <span className="sr-only"> {t('billing.account.perMonthSr')}</span>
                {' · '}{t('billing.account.monthlyCycle')}
              </>
            ) : (
              t('billing.account.monthlyCycle')
            )}
          </p>
        </div>

        {timelineEnd && (
          <div className="rounded-md bg-surface-2 p-4">
            <h3 id="plan-timeline-title" className="sr-only">{t('billing.account.timeline.title')}</h3>
            <ol className="flex flex-col gap-3" aria-labelledby="plan-timeline-title" data-testid="plan-timeline">
              <li className="flex items-start gap-3">
                <span className="mt-0.5 grid size-6 shrink-0 place-items-center rounded-full border-2 border-input bg-surface" aria-hidden="true">
                  <span className="size-2 rounded-full bg-muted-foreground" />
                </span>
                <p className="text-sm">
                  <span className="font-semibold">{t('billing.account.timeline.today')}</span>{' '}
                  <span className="text-muted-foreground">· {t('billing.account.timeline.todayPlan', { plan: name })}</span>
                </p>
              </li>
              <li className="flex items-start gap-3">
                <span
                  className={cn('mt-0.5 grid size-6 shrink-0 place-items-center rounded-full text-xs', TONE_CLASSES[timelineEnd.tone])}
                  aria-hidden="true"
                >
                  <FontAwesomeIcon icon={timelineEnd.icon} />
                </span>
                <div className="flex min-w-0 flex-1 flex-col gap-2 sm:flex-row sm:items-center sm:justify-between">
                  <div className="min-w-0">
                    <p className="text-sm font-semibold tabular-nums">{timelineEnd.title}</p>
                    {timelineEnd.text && <p className="text-sm text-muted-foreground">{timelineEnd.text}</p>}
                  </div>
                  {timelineEnd.action && (
                    <Button variant="outline" size="sm" className="shrink-0" loading={keeping} onClick={onKeep}>
                      {timelineEnd.action}
                    </Button>
                  )}
                </div>
              </li>
            </ol>
          </div>
        )}

        {isFree && (
          <ul className="grid gap-2 text-sm sm:grid-cols-2" aria-label={t('billing.account.includedInPlan', { plan: name })}>
            {planFeatureItems(t, subscription.limits).map((item) => (
              <li key={item.key} className="flex gap-2.5" data-feature={item.key} data-included={item.included}>
                <FontAwesomeIcon
                  icon={item.included ? faCheck : faMinus}
                  aria-hidden="true"
                  className={cn('mt-0.5 size-4 shrink-0', item.included ? 'text-success' : 'text-muted-foreground')}
                />
                <span className={cn(!item.included && 'text-muted-foreground')}>
                  <span className="sr-only">{item.included ? t('plans.included') : t('plans.notIncluded')} </span>
                  {item.text}
                </span>
              </li>
            ))}
          </ul>
        )}

        <div className="mt-auto flex flex-col gap-3 pt-1 sm:flex-row">
          {isFree ? (
            <>
              <Button asChild variant="primary" leftIcon={<FontAwesomeIcon icon={faRocket} aria-hidden="true" />}>
                <Link to={PLAN_CHANGE_URL}>{t('billing.account.upgrade')}</Link>
              </Button>
              <Link to="/#planos" className={buttonClasses({ variant: 'outline' })}>{t('billing.account.comparePlans')}</Link>
            </>
          ) : (
            <Button asChild variant="secondary" leftIcon={<FontAwesomeIcon icon={faArrowRightArrowLeft} aria-hidden="true" />}>
              <Link to={PLAN_CHANGE_URL}>{t('billing.account.changePlan')}</Link>
            </Button>
          )}
        </div>
      </div>
    </Card>
  );
};

export default PlanHeroCard;
