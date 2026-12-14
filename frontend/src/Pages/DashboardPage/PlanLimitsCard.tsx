import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faBullhorn, faCircleCheck, faCircleExclamation, faInfinity, faLock, faPlug, faTag,
  faTriangleExclamation, faUserGroup, faUsers, type IconDefinition,
} from '@fortawesome/free-solid-svg-icons';
import { faInstagram } from '@fortawesome/free-brands-svg-icons';
import { Badge, Button, Card, Skeleton, SkeletonGroup, cn, textLinkClasses } from '../../Components/ui';
import { planName } from '../../Components/billing/planFormat';
import type { PlanInfo, PlanKey, PlanLimits, SubscriptionInfo } from '../../types/billing';
import { eyebrowClasses } from './PlanSummaryCard';
import { formatFull } from './dashboardFormat';

/** Share of the limit from which the meter warns ("Quase no limite"). */
export const NEAR_LIMIT_RATIO = 0.8;

export type LimitLevel = 'ok' | 'near' | 'reached' | 'unlimited';

/** Level of a numeric limit: `null` max = unlimited; ≥ 80 % near; ≥ 100 % reached. */
export const limitLevel = (current: number, max: number | null): LimitLevel => {
  if (max === null) return 'unlimited';
  if (max <= 0 || current >= max) return 'reached';
  return current / max >= NEAR_LIMIT_RATIO ? 'near' : 'ok';
};

const BAR_CLASS: Record<'ok' | 'near' | 'reached', string> = {
  ok: 'bg-primary',
  near: 'bg-warning',
  reached: 'bg-danger',
};

/** First plan of the catalog that has the feature (research R6): never a fixed plan name. */
export const firstPlanWith = (
  plans: readonly PlanInfo[], has: (limits: PlanLimits) => boolean,
): PlanKey | null => plans.find((plan) => has(plan.limits))?.key ?? null;

interface LimitMeterProps {
  id: string;
  icon: IconDefinition;
  name: string;
  current: number;
  max: number | null;
}

/** Numeric usage of a limit with bar and state in text (docs/design/dashboard.md §5.1). */
const LimitMeter = ({ id, icon, name, current, max }: LimitMeterProps) => {
  const { t, i18n } = useTranslation();
  const locale = i18n.language;
  const level = limitLevel(current, max);
  const currentText = formatFull(current, locale);
  const valueText = max === null
    ? t('dashboard.limits.unlimited', { current: currentText })
    : t('dashboard.limits.of', { current: currentText, max: formatFull(max, locale) });

  return (
    <li data-testid={`limit-${id}`} data-level={level}>
      <div className="flex items-baseline justify-between gap-2">
        <span className="flex items-center gap-2 text-sm font-semibold text-foreground">
          <FontAwesomeIcon icon={icon} fixedWidth className="text-muted-foreground" aria-hidden="true" />
          {name}
        </span>
        <span className="flex items-center gap-1.5 text-sm tabular-nums text-foreground">
          {level === 'unlimited' && <FontAwesomeIcon icon={faInfinity} className="text-muted-foreground" aria-hidden="true" />}
          {valueText}
        </span>
      </div>
      {max !== null && (
        <div
          role="progressbar"
          aria-valuemin={0}
          aria-valuemax={max}
          aria-valuenow={Math.min(current, max)}
          aria-label={t('dashboard.limits.aria', { name, current: currentText, max: formatFull(max, locale) })}
          className="mt-2 h-2 overflow-hidden rounded-full bg-muted"
        >
          <div
            className={cn('h-full rounded-full motion-safe:transition-[width]', BAR_CLASS[level === 'unlimited' ? 'ok' : level])}
            style={{ width: `${max > 0 ? Math.min(100, Math.round((current / max) * 100)) : 100}%` }}
          />
        </div>
      )}
      {level === 'near' && (
        <p className="mt-1.5 flex flex-wrap items-center gap-x-2 text-xs text-foreground">
          <FontAwesomeIcon icon={faTriangleExclamation} className="text-warning" aria-hidden="true" />
          <span>{t('dashboard.limits.near')}</span>
          <Link to="/#planos" className={cn(textLinkClasses, 'min-h-0 text-xs')}>{t('dashboard.plan.seePlans')}</Link>
        </p>
      )}
      {level === 'reached' && (
        <div className="mt-1.5 flex flex-wrap items-center gap-x-3 gap-y-2">
          <p className="flex items-center gap-2 text-xs text-foreground">
            <FontAwesomeIcon icon={faCircleExclamation} className="text-danger" aria-hidden="true" />
            {t('dashboard.limits.reached')}
          </p>
          <Button asChild size="sm">
            <Link to="/account/plan/change">{t('dashboard.plan.upgrade')}</Link>
          </Button>
        </div>
      )}
    </li>
  );
};

interface FeatureRowProps {
  id: string;
  icon: IconDefinition;
  name: string;
  included: boolean;
  requiredPlan: PlanKey | null;
}

/** Included / unavailable feature with the plan that unlocks it (docs/design/dashboard.md §5.2). */
const FeatureAvailabilityRow = ({ id, icon, name, included, requiredPlan }: FeatureRowProps) => {
  const { t } = useTranslation();
  return (
    <li className="flex flex-wrap items-center gap-3 p-3" data-testid={`feature-${id}`}>
      <FontAwesomeIcon
        icon={included ? faCircleCheck : faLock}
        fixedWidth
        className={included ? 'text-success' : 'text-muted-foreground'}
        aria-hidden="true"
      />
      <span className="flex min-w-0 flex-1 items-center gap-2 text-sm font-semibold text-foreground">
        <FontAwesomeIcon icon={icon} fixedWidth className="text-muted-foreground" aria-hidden="true" />
        {name}
      </span>
      {included ? (
        <Badge variant="success">{t('dashboard.features.included')}</Badge>
      ) : (
        <>
          <Badge variant="neutral">{t('dashboard.features.unavailable')}</Badge>
          {requiredPlan && (
            <span className="basis-full text-sm text-muted-foreground sm:basis-auto">
              {t('dashboard.features.from', { plan: planName(t, requiredPlan) })}
              {' '}
              <Link to="/#planos" className={cn(textLinkClasses, 'min-h-0')}>{t('dashboard.plan.seePlans')}</Link>
            </span>
          )}
        </>
      )}
    </li>
  );
};

export interface PlanLimitsCardProps {
  subscription: SubscriptionInfo | null;
  plans: readonly PlanInfo[];
  loading: boolean;
}

/**
 * "Limites do seu plano" (docs/design/dashboard.md §5, FR-012/013): campaigns and brands as
 * "X de Y" with a bar (≥ 80 % warning, 100 % danger + upgrade CTA, `null` = "Ilimitado"), team
 * members, and team / MCP / Instagram availability with the first plan that includes each one.
 */
export const PlanLimitsCard = ({ subscription, plans, loading }: PlanLimitsCardProps) => {
  const { t, i18n } = useTranslation();
  const titleId = 'dashboard-limits-title';

  let body: ReactNode;
  if (loading || !subscription) {
    body = (
      <SkeletonGroup label={t('dashboard.welcome.loading')} className="mt-4 grid gap-5 sm:grid-cols-2">
        {[0, 1, 2].map((index) => (
          <div key={index} className="flex flex-col gap-2">
            <Skeleton className="h-4 w-32" />
            <Skeleton className="h-2 w-full" />
          </div>
        ))}
      </SkeletonGroup>
    );
  } else {
    const { usage, limits } = subscription;
    const members = usage.members;
    body = (
      <>
        <ul className="mt-4 grid gap-5 sm:grid-cols-2">
          <LimitMeter id="campaigns" icon={faBullhorn} name={t('dashboard.limits.campaigns')} current={usage.campaigns} max={limits.campaigns} />
          <LimitMeter id="brands" icon={faTag} name={t('dashboard.limits.brands')} current={usage.brands} max={limits.brands} />
          <li data-testid="limit-members">
            <div className="flex items-baseline justify-between gap-2">
              <span className="flex items-center gap-2 text-sm font-semibold text-foreground">
                <FontAwesomeIcon icon={faUsers} fixedWidth className="text-muted-foreground" aria-hidden="true" />
                {t('dashboard.limits.members')}
              </span>
              <span className="flex items-center gap-1.5 text-sm tabular-nums text-foreground">
                {limits.team ? (
                  <>
                    <FontAwesomeIcon icon={faInfinity} className="text-muted-foreground" aria-hidden="true" />
                    {t('dashboard.limits.unlimited', { current: formatFull(members, i18n.language) })}
                  </>
                ) : t('dashboard.features.unavailable')}
              </span>
            </div>
            <p className="mt-1.5 text-xs text-muted-foreground">
              {t('dashboard.limits.membersCount', { count: members, total: formatFull(members, i18n.language) })}
            </p>
          </li>
        </ul>
        <ul className="mt-6 divide-y divide-border rounded-md border border-border">
          <FeatureAvailabilityRow
            id="team"
            icon={faUserGroup}
            name={t('dashboard.features.team')}
            included={limits.team}
            requiredPlan={firstPlanWith(plans, (plan) => plan.team)}
          />
          <FeatureAvailabilityRow
            id="mcp"
            icon={faPlug}
            name={t('dashboard.features.mcp')}
            included={limits.mcp}
            requiredPlan={firstPlanWith(plans, (plan) => plan.mcp)}
          />
          <FeatureAvailabilityRow
            id="instagram"
            icon={faInstagram}
            name={t('dashboard.features.instagram')}
            included={limits.allSocialActions}
            requiredPlan={firstPlanWith(plans, (plan) => plan.allSocialActions)}
          />
        </ul>
      </>
    );
  }

  return (
    <Card as="section" aria-labelledby={titleId} aria-busy={loading || undefined} className="p-5 lg:col-span-7" data-testid="dashboard-limits">
      <h2 id={titleId} className={eyebrowClasses}>{t('dashboard.limits.title')}</h2>
      {body}
    </Card>
  );
};

export default PlanLimitsCard;
