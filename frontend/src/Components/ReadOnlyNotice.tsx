import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faEye } from '@fortawesome/free-solid-svg-icons';
import { cn } from './ui';

export interface ReadOnlyNoticeProps {
  /** Owner of the brand ("Peça a {dono}…"). */
  ownerName?: string | null;
  /** `personal`: the participants text (personal data hidden). */
  variant?: 'write' | 'personal';
  className?: string;
}

/**
 * Read access notice (feature 016, docs/design/teams.md §6.3): compact info box under the page
 * header, without close button. The actions the user cannot do are hidden, not disabled.
 */
const ReadOnlyNotice = ({ ownerName, variant = 'write', className }: ReadOnlyNoticeProps) => {
  const { t } = useTranslation();
  const title = variant === 'personal' ? t('access.personalHiddenTitle') : t('access.readOnlyTitle');
  const text = variant === 'personal'
    ? t('access.personalHiddenText')
    : t('access.readOnlyText', { owner: ownerName || t('access.theOwner') });
  return (
    <div
      role="note"
      className={cn('flex gap-3 rounded-md border border-l-4 border-info/30 border-l-info bg-info-subtle p-4 text-sm text-foreground', className)}
    >
      <FontAwesomeIcon icon={faEye} className="mt-0.5 text-info" aria-hidden="true" />
      <div className="min-w-0">
        <p className="font-semibold">{title}</p>
        <p className="mt-1">{text}</p>
      </div>
    </div>
  );
};

export default ReadOnlyNotice;
