import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { INSTAGRAM_BADGE_ICON } from '../Services/entryActionCatalog';
import { cn } from './ui';

/**
 * `faInstagram` badge on the bottom-right corner of an Instagram action tile (docs/design/
 * entry-methods.md §12.1): the tile itself uses the `primary` token, never the Instagram brand
 * color. Decorative: the tile is `aria-hidden` and must be `relative`.
 */
const InstagramBadge = ({ className }: { className?: string }) => (
  <span
    aria-hidden="true"
    className={cn(
      'absolute -bottom-1.5 -right-1.5 grid size-5 place-items-center rounded-full border border-border bg-surface',
      'text-[0.6875rem] text-foreground shadow-sm',
      className,
    )}
  >
    <FontAwesomeIcon icon={INSTAGRAM_BADGE_ICON} />
  </span>
);

export default InstagramBadge;
