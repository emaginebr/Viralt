import { cn } from '../ui/cn';
import { resolveImageSrc } from '../../Services/imageUrl';
import {
  BG_IMAGE_MODE, BG_OVERLAY, toBgImageMode, toBgOverlay, type BgImageMode, type BgOverlay, type CampaignInfo,
} from '../../types/campaign';

/** Classes of the image layer by mode (docs/design/components.md §24.2). */
const MODE_CLASSES: Record<BgImageMode, string> = {
  [BG_IMAGE_MODE.COVER]: 'bg-cover bg-center bg-no-repeat',
  [BG_IMAGE_MODE.TILE]: 'bg-auto bg-repeat bg-top-left',
  // `campaign-bg-fixed` falls back to `scroll` on touch screens (theme.css).
  [BG_IMAGE_MODE.FIXED]: 'bg-cover bg-center bg-no-repeat campaign-bg-fixed',
};

/** Opacity of the layer by level (tokens.md §8.4); the values change with the campaign tone. */
const OVERLAY_CLASSES: Record<Exclude<BgOverlay, 0>, string> = {
  [BG_OVERLAY.LIGHT]: 'opacity-(--overlay-light)',
  [BG_OVERLAY.MEDIUM]: 'opacity-(--overlay-medium)',
  [BG_OVERLAY.STRONG]: 'opacity-(--overlay-strong)',
};

/** Opacity class of a layer level (`null` for None: no layer is rendered). */
export const overlayOpacityClass = (overlay: number | null | undefined): string | null => {
  const level = toBgOverlay(overlay);
  return level === BG_OVERLAY.NONE ? null : OVERLAY_CLASSES[level];
};

/** CSS `url("…")` with `"` and `\` escaped (and line breaks dropped). */
export const cssImageUrl = (url: string): string =>
  `url("${url.replace(/[\r\n]/g, '').replace(/["\\]/g, '\\$&')}")`;

/** Resolved background image of a campaign (`bgImageUrl`, or a legacy link), or `null`. */
export const campaignBackgroundSrc = (campaign: Pick<CampaignInfo, 'bgImage' | 'bgImageUrl'>): string | null =>
  resolveImageSrc(campaign.bgImageUrl, campaign.bgImage);

/** Solid panel for sections that would otherwise sit on the background image (§24.3). */
export const BG_PANEL_CLASSES = 'rounded-xl border border-border bg-surface p-4 shadow-md @sm/page:p-5';

export interface CampaignBackgroundProps {
  /** Resolved image URL; nothing is rendered without it. */
  imageUrl: string | null;
  /** 1 Cover, 2 Tile, 3 Fixed (unknown → Cover). */
  mode?: number | null;
  /** 0 None, 1 Light, 2 Medium, 3 Strong (unknown → Medium). */
  overlay?: number | null;
  /**
   * `false` renders "Fixa ao rolar" as "Cobrir": the builder preview cannot use `fixed` and in the
   * widget iframe (as tall as its content) it has no effect (§24.2).
   */
  allowFixed?: boolean;
}

/**
 * Decorative background of the campaign area (docs/design/components.md §24.1): image + layer in the
 * `background` color of the active tone, behind the content. The parent must be `relative isolate`
 * and keep its `bg-background` (the color shows while the image loads or if it fails). `inset-0` +
 * `overflow-hidden`: never a horizontal scroll.
 */
const CampaignBackground = ({ imageUrl, mode, overlay, allowFixed = true }: CampaignBackgroundProps) => {
  if (!imageUrl) return null;
  const resolvedMode = toBgImageMode(mode);
  const displayMode = resolvedMode === BG_IMAGE_MODE.FIXED && !allowFixed ? BG_IMAGE_MODE.COVER : resolvedMode;
  const resolvedOverlay = toBgOverlay(overlay);
  const overlayClass = overlayOpacityClass(resolvedOverlay);

  return (
    <div
      aria-hidden="true"
      data-testid="campaign-bg"
      data-bg-mode={displayMode}
      data-bg-overlay={resolvedOverlay}
      className="pointer-events-none absolute inset-0 -z-10 overflow-hidden"
    >
      <div
        data-testid="campaign-bg-image"
        className={cn('absolute inset-0', MODE_CLASSES[displayMode])}
        style={{ backgroundImage: cssImageUrl(imageUrl) }}
      />
      {overlayClass && (
        <div data-testid="campaign-bg-overlay" className={cn('absolute inset-0 bg-background', overlayClass)} />
      )}
    </div>
  );
};

export default CampaignBackground;
