import type { TFunction } from 'i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { cn } from './ui/cn';
import { getBrandNetworkVisual, brandNetworkTileStyle } from '../Services/brandNetworkCatalog';

export interface BrandNetworkTileProps {
  network: number;
  /** `sm` = size-7 (list cards, menu), `md` = size-9 (form rows). */
  size?: 'sm' | 'md';
  className?: string;
}

/**
 * Tile of a brand network in the panel (docs/design/brands.md §3): official icon on the platform
 * color (`--color-platform-<k>` + `-ink`); the extra link uses the neutral `bg-muted` tile. Always
 * decorative: the network name is next to it (or in `sr-only`).
 */
export const BrandNetworkTile = ({ network, size = 'md', className }: BrandNetworkTileProps) => {
  const visual = getBrandNetworkVisual(network);
  const style = brandNetworkTileStyle(network);
  return (
    <span
      aria-hidden="true"
      style={style ?? undefined}
      className={cn(
        'grid shrink-0 place-items-center rounded-md',
        size === 'sm' ? 'size-7 text-sm' : 'size-9',
        !style && 'bg-muted text-muted-foreground',
        className,
      )}
    >
      <FontAwesomeIcon icon={visual.icon} />
    </span>
  );
};

/** Translated name of a network (`brands.networks.<key>`), falling back to the API name. */
export const brandNetworkName = (t: TFunction, network: number, apiName?: string | null): string => {
  const { key } = getBrandNetworkVisual(network);
  const fullKey = `brands.networks.${key}`;
  const translated = t(fullKey, { defaultValue: apiName || key });
  return translated === fullKey ? (apiName || key) : translated;
};

export default BrandNetworkTile;
