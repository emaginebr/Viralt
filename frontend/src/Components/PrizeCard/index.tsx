import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faTrophy } from '@fortawesome/free-solid-svg-icons';
import { PrizeInfo } from '../../types/prize';
import { resolveImageSrc } from '../../Services/imageUrl';

interface PrizeCardProps {
  prize: PrizeInfo;
  /** 1-based position in the prize list ("1º prêmio"). */
  position?: number;
}

/** Prize card: Card `highlight` with the brand edge (docs/design/components.md §21). */
const PrizeCard = ({ prize, position }: PrizeCardProps) => {
  const { t } = useTranslation();
  // Resolved URL (`imageUrl`); a legacy link still works, a bare key is never used as src.
  const imageSrc = resolveImageSrc(prize.imageUrl, prize.image);

  return (
    <article className="brand-edge flex h-full flex-col rounded-lg text-surface-foreground shadow-pop">
      {imageSrc ? (
        <img
          src={imageSrc}
          alt={prize.title}
          className="h-36 w-full rounded-t-[calc(var(--radius-lg)-2px)] object-cover"
        />
      ) : (
        <div
          aria-hidden="true"
          className="grid h-36 w-full place-items-center rounded-t-[calc(var(--radius-lg)-2px)] bg-surface-2 text-4xl text-accent"
        >
          <FontAwesomeIcon icon={faTrophy} />
        </div>
      )}
      <div className="perforation" />
      <div className="flex flex-1 flex-col gap-1 p-4">
        {position !== undefined && (
          <p className="text-xs font-semibold uppercase tracking-wide text-foreground">
            {t('prize.position', { position })}
          </p>
        )}
        <h3 className="font-display text-lg font-semibold">{prize.title}</h3>
        {prize.description && <p className="text-sm text-muted-foreground">{prize.description}</p>}
        <p className="mt-auto pt-2 text-sm text-muted-foreground">{t('prize.quantity', { count: prize.quantity })}</p>
        {prize.minEntriesRequired != null && prize.minEntriesRequired > 0 && (
          <p className="text-sm text-muted-foreground">{t('prize.min_entries', { count: prize.minEntriesRequired })}</p>
        )}
      </div>
    </article>
  );
};

export default PrizeCard;
