import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faCircleCheck,
  faCircleExclamation,
  faCircleMinus,
  faClock,
  faHourglassHalf,
  faStar,
  type IconDefinition,
} from '@fortawesome/free-solid-svg-icons';
import type { BadgeVariant } from '../../Components/ui';
import { billingTime } from '../../Components/billing/billingFormat';
import type { SubscriptionInfo } from '../../types/billing';

const BADGE_ICONS: Partial<Record<BadgeVariant, IconDefinition>> = {
  success: faCircleCheck,
  warning: faClock,
  danger: faCircleExclamation,
  info: faHourglassHalf,
  neutral: faCircleMinus,
  primary: faStar,
};

/** Icon of a status badge: the state is never only color (docs/design/account-plan.md §5). */
export const badgeIcon = (variant: BadgeVariant) => {
  const icon = BADGE_ICONS[variant];
  return icon ? <FontAwesomeIcon icon={icon} /> : undefined;
};

/** A renewal is unpaid (alert, timeline and next charge in the "overdue" state). */
export const isOverdue = (subscription: SubscriptionInfo): boolean =>
  subscription.overdue || subscription.status === 'overdue';

/** Last day to pay an overdue renewal (the same date the status alert shows). */
export const overdueDeadline = (subscription: SubscriptionInfo): string | null =>
  subscription.nextDueDate ?? subscription.planRenewsAt;

/** Calendar days from today to `value` in the browser time zone (NaN when unknown). */
export const calendarDaysUntil = (value: string | null | undefined, now: Date = new Date()): number => {
  const time = billingTime(value);
  if (Number.isNaN(time)) return Number.NaN;
  const target = new Date(time);
  const start = Date.UTC(now.getFullYear(), now.getMonth(), now.getDate());
  const end = Date.UTC(target.getFullYear(), target.getMonth(), target.getDate());
  return Math.round((end - start) / 86_400_000);
};

/** Shared class of the short uppercase labels ("Seu plano", "Próxima cobrança"). */
export const eyebrowClasses = 'text-xs font-semibold uppercase tracking-wide text-muted-foreground';

/** Shared class of the block titles (h2). */
export const blockTitleClasses = 'font-display text-xl font-semibold';
