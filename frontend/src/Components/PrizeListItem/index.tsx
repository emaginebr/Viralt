import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faTrophy } from '@fortawesome/free-solid-svg-icons';
import type { PrizeInfo } from '../../types/prize';
import { resolveImageSrc } from '../../Services/imageUrl';
import { cn } from '../ui';

export interface PrizeListItemProps {
  prize: PrizeInfo;
  /** 1-based position in the prize list ("1º prêmio"). */
  position: number;
  /** First prize: brand edge (docs/design/campaign-page-layout.md §6.5). */
  highlight?: boolean;
  /** Beyond the "Ver todos" limit: out of the layout and of the accessibility tree. */
  hidden?: boolean;
}

/**
 * Prize as one row of the public page (§6.5): thumbnail, position, name in up to 2 lines and one
 * detail line ("2 unidades · {descrição}" or the minimum of points). The full description stays in
 * the row's `title` and in the terms (decision D5: no detail modal). `PrizeCard` stays for the
 * other uses.
 */
const PrizeListItem = ({ prize, position, highlight = false, hidden = false }: PrizeListItemProps) => {
  const { t } = useTranslation();
  // Resolved URL (`imageUrl`); a legacy link still works, a bare key is never used as src.
  const imageSrc = resolveImageSrc(prize.imageUrl, prize.image);
  const description = prize.description?.trim() || null;
  const minPoints = prize.minEntriesRequired != null && prize.minEntriesRequired > 0 ? prize.minEntriesRequired : null;
  const detail = [
    t('prize.quantity', { count: prize.quantity }),
    minPoints !== null ? t('prize.min_points', { count: minPoints }) : description,
  ].filter(Boolean).join(' · ');

  return (
    <li
      hidden={hidden}
      title={description ?? undefined}
      className={cn('flex items-center gap-3 rounded-lg p-2', highlight ? 'brand-edge' : 'bg-surface-2')}
    >
      {imageSrc ? (
        // The name is in the text next to it: the thumbnail is decorative.
        <img src={imageSrc} alt="" className="size-14 shrink-0 rounded-md object-cover" />
      ) : (
        <span
          aria-hidden="true"
          className={cn(
            'grid size-14 shrink-0 place-items-center rounded-md text-2xl text-accent',
            highlight ? 'bg-surface-2' : 'bg-surface',
          )}
        >
          <FontAwesomeIcon icon={faTrophy} />
        </span>
      )}
      <div className="min-w-0 flex-1">
        <p className="text-xs font-semibold uppercase tracking-wide">{t('prize.position', { position })}</p>
        <h3 className="line-clamp-2 break-words font-display text-base font-semibold leading-snug">{prize.title}</h3>
        <p className="line-clamp-1 break-words text-xs text-muted-foreground">{detail}</p>
      </div>
    </li>
  );
};

export default PrizeListItem;
