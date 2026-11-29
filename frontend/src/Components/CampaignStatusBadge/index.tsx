import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faBoxArchive,
  faCircleQuestion,
  faCirclePause,
  faCirclePlay,
  faClock,
  faFlagCheckered,
  faPen,
  type IconDefinition,
} from '@fortawesome/free-solid-svg-icons';
import { Badge, type BadgeVariant } from '../ui/Badge';

interface StatusConfig {
  key: string;
  variant: BadgeVariant;
  icon: IconDefinition;
}

/**
 * Fixed mapping, always text + icon + color (docs/design/components.md §15).
 * Values follow the backend `campaigns.status` column (specs/001-sweepwidget-clone/data-model.md):
 * 0 Draft, 1 Scheduled, 2 Active, 3 Ended, 4 Paused, 5 Archived. `DevSeedService` writes 2 for a
 * live campaign and `AdminQuery.dashboardAnalytics` counts `Status == 2` as active.
 */
const CAMPAIGN_STATUS: Record<number, StatusConfig> = {
  0: { key: 'draft', variant: 'neutral', icon: faPen },
  1: { key: 'scheduled', variant: 'primary', icon: faClock },
  2: { key: 'active', variant: 'success', icon: faCirclePlay },
  3: { key: 'ended', variant: 'info', icon: faFlagCheckered },
  4: { key: 'paused', variant: 'warning', icon: faCirclePause },
  5: { key: 'archived', variant: 'neutral', icon: faBoxArchive },
};

const UNKNOWN_STATUS: StatusConfig = { key: 'unknown', variant: 'neutral', icon: faCircleQuestion };

export const CAMPAIGN_STATUS_VALUES = [0, 1, 2, 3, 4, 5];

export const campaignStatusKey = (status: number): string =>
  `campaignStatus.${(CAMPAIGN_STATUS[status] ?? UNKNOWN_STATUS).key}`;

/**
 * Campaign types, following `campaigns.entry_type` (specs/001-sweepwidget-clone/data-model.md;
 * the column defaults to 1): 1 Sorteio, 2 Leaderboard, 3 Contest, 4 Cupom.
 * Any other value (0, null, legacy data) is unknown and never mapped to a type.
 */
export const ENTRY_TYPE_DRAW = 1;
export const ENTRY_TYPE_LEADERBOARD = 2;
export const ENTRY_TYPE_CONTEST = 3;
export const ENTRY_TYPE_COUPON = 4;

export const ENTRY_TYPE_VALUES = [ENTRY_TYPE_DRAW, ENTRY_TYPE_LEADERBOARD, ENTRY_TYPE_CONTEST, ENTRY_TYPE_COUPON];

/** Default type of a new campaign (same as the database default). */
export const DEFAULT_ENTRY_TYPE = ENTRY_TYPE_DRAW;

const ENTRY_TYPE_KEYS: Record<number, string> = {
  [ENTRY_TYPE_DRAW]: 'draw',
  [ENTRY_TYPE_LEADERBOARD]: 'leaderboard',
  [ENTRY_TYPE_CONTEST]: 'contest',
  [ENTRY_TYPE_COUPON]: 'coupon',
};

/** Short name of a known type (`draw`, `leaderboard`…), or `unknown`. */
export const entryTypeName = (entryType: number | null | undefined): string =>
  (entryType === null || entryType === undefined ? undefined : ENTRY_TYPE_KEYS[entryType]) ?? 'unknown';

export const isKnownEntryType = (entryType: number | null | undefined): boolean =>
  entryTypeName(entryType) !== 'unknown';

export const entryTypeKey = (entryType: number | null | undefined): string =>
  `entryType.${entryTypeName(entryType)}`;

interface CampaignStatusBadgeProps {
  status: number;
  className?: string;
  /** Render nothing for an unknown status instead of the "unknown" badge (public pages). */
  hideUnknown?: boolean;
}

export const CampaignStatusBadge = ({ status, className, hideUnknown = false }: CampaignStatusBadgeProps) => {
  const { t } = useTranslation();
  const known = CAMPAIGN_STATUS[status];
  if (!known && hideUnknown) return null;
  const config = known ?? UNKNOWN_STATUS;
  return (
    <Badge variant={config.variant} icon={<FontAwesomeIcon icon={config.icon} />} className={className}>
      {t(campaignStatusKey(status))}
    </Badge>
  );
};
