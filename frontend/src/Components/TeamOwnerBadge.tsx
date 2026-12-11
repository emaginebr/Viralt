import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faEye, faUserGroup } from '@fortawesome/free-solid-svg-icons';
import { Badge, cn } from './ui';
import { useCurrentUserId } from '../hooks/useCurrentUserId';
import { accessOf, isTeamItem, type AccessCarrier } from '../types/access';

export interface TeamOwnerBadgeProps {
  /** Brand or campaign with `owner`/`access`. */
  item: AccessCarrier | null | undefined;
  /** Also show "Pode editar" / "Só leitura" (default true). */
  showAccess?: boolean;
  className?: string;
}

/** First name of the owner ("Carla Mendes" → "Carla"). */
const firstName = (name: string): string => name.trim().split(/\s+/)[0] ?? name;

/**
 * "Time de {dono}" badges (feature 016, docs/design/teams.md §6.1): only on items of another owner.
 * The access is always written ("Pode editar" / "Só leitura"), never only a color.
 */
const TeamOwnerBadge = ({ item, showAccess = true, className }: TeamOwnerBadgeProps) => {
  const { t } = useTranslation();
  const userId = useCurrentUserId();
  if (!isTeamItem(item, userId)) return null;

  const ownerName = item?.owner?.name ?? '';
  const access = accessOf(item);

  return (
    <span className={cn('inline-flex flex-wrap items-center gap-1.5', className)}>
      {ownerName && (
        <Badge
          variant="info"
          icon={<FontAwesomeIcon icon={faUserGroup} />}
          className="max-w-[12rem] truncate"
          title={t('access.teamOfLabel', { name: ownerName })}
        >
          <span className="sr-only">{t('access.teamOfLabel', { name: ownerName })}</span>
          <span aria-hidden="true">{t('access.teamOf', { name: firstName(ownerName) })}</span>
        </Badge>
      )}
      {showAccess && (access.canWrite ? (
        <Badge variant="success">{t('access.canWrite')}</Badge>
      ) : (
        <Badge variant="neutral" icon={<FontAwesomeIcon icon={faEye} />}>{t('access.readOnly')}</Badge>
      ))}
    </span>
  );
};

export default TeamOwnerBadge;
