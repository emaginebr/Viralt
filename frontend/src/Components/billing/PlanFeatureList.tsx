import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faCheck, faMinus } from '@fortawesome/free-solid-svg-icons';
import type { PlanLimits } from '../../types/billing';
import { cn } from '../ui';

interface FeatureItem {
  key: string;
  included: boolean;
  text: string;
}

/** The six lines of a plan, always in the same order (docs/design/pricing.md §2.3). */
export const planFeatureItems = (t: (key: string, options?: Record<string, unknown>) => string, limits: PlanLimits): FeatureItem[] => [
  {
    key: 'campaigns',
    included: true,
    text: limits.campaigns === null
      ? t('plans.feature.campaignsUnlimited')
      : t('plans.feature.campaigns', { count: limits.campaigns }),
  },
  {
    key: 'brands',
    included: true,
    text: limits.brands === null
      ? t('plans.feature.brandsUnlimited')
      : t('plans.feature.brands', { count: limits.brands }),
  },
  {
    key: 'team',
    included: limits.team,
    text: limits.team ? t('plans.feature.teamUnlimited') : t('plans.feature.teamNone'),
  },
  {
    key: 'social',
    // Partial on Free ("only visit"), never absent.
    included: true,
    text: limits.allSocialActions ? t('plans.feature.socialAll') : t('plans.feature.socialVisitOnly'),
  },
  {
    key: 'mcp',
    included: limits.mcp,
    text: limits.mcp ? t('plans.feature.mcp') : t('plans.feature.mcpNone'),
  },
  {
    key: 'badge',
    included: !limits.viraltBadge,
    text: limits.viraltBadge ? t('plans.feature.badgeShown') : t('plans.feature.badgeHidden'),
  },
];

interface PlanFeatureListProps {
  limits: PlanLimits;
  className?: string;
}

/** Feature list of a plan card: ✓/— with an `sr-only` "Incluído:"/"Não incluído:" prefix. */
export const PlanFeatureList = ({ limits, className }: PlanFeatureListProps) => {
  const { t } = useTranslation();
  return (
    <ul className={cn('flex flex-col gap-3 text-sm', className)}>
      {planFeatureItems(t, limits).map((item) => (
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
  );
};

export default PlanFeatureList;
