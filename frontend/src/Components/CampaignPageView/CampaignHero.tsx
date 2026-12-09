import { useRef, useState, type MouseEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faArrowDown, faChevronDown, faCirclePlay, faTrophy } from '@fortawesome/free-solid-svg-icons';
import type { CampaignInfo } from '../../types/campaign';
import type { PrizeInfo } from '../../types/prize';
import type { PageBand } from '../../hooks/useContainerWidth';
import { useLineClamp } from '../../hooks/useLineClamp';
import { resolveImageSrc } from '../../Services/imageUrl';
import { CampaignStatusBadge } from '../CampaignStatusBadge';
import CountdownTimer from '../CountdownTimer';
import BrandLogo from '../BrandLogo';
import { getYoutubeEmbedUrl } from '../campaignTheme';
import { Button, Modal, cn } from '../ui';

/** What the hero countdown shows (decided by the page from the campaign state). */
export interface HeroCountdown {
  /** False: no countdown (campaign without end and not scheduled). */
  show: boolean;
  /** "Encerrada em {data}" (ended or paused). */
  ended: boolean;
  /** Future start of a scheduled campaign ("Começa em"). */
  startDate: string | null;
}

export interface CampaignHeroProps {
  campaign: CampaignInfo;
  prizes: readonly PrizeInfo[];
  band: PageBand;
  isPreview: boolean;
  /** Prefixed element id (the preview lives inside the builder page). */
  id: (name: string) => string;
  countdown: HeroCountdown;
  /** "1º prêmio: …" teaser activated: the page scrolls to `#prizes` and focuses it. */
  onPrizeTeaser: () => void;
}

/**
 * Hero of the public page (docs/design/campaign-page-layout.md §6.1): cover + scrim, title,
 * description in 3 lines with "Ver mais", the "1º prêmio" teaser (one column only), the
 * "Assistir ao vídeo" button (video in a modal, decision D4) and the compact countdown. Always the
 * dark set (`data-tone="dark"`).
 */
const CampaignHero = ({ campaign, prizes, band, isPreview, id, countdown, onPrizeTeaser }: CampaignHeroProps) => {
  const { t } = useTranslation();
  const [descriptionExpanded, setDescriptionExpanded] = useState(false);
  const [videoOpen, setVideoOpen] = useState(false);
  const descriptionRef = useRef<HTMLParagraphElement>(null);

  const description = campaign.description?.trim() ? campaign.description : '';
  // Measured with the clamp on; the preview measures once, without an observer.
  const clamped = useLineClamp(descriptionRef, `${description}|${descriptionExpanded}`, !isPreview);
  const showsDescriptionToggle = descriptionExpanded || clamped;

  // Cover by its resolved URL (`topImageUrl`); a legacy link still works, a bare key never is a src.
  const coverSrc = resolveImageSrc(campaign.topImageUrl, campaign.topImage);
  const youtubeEmbed = getYoutubeEmbedUrl(campaign.youtubeUrl);
  const firstPrize = prizes[0] ?? null;
  const showsTeaser = band === 'compact' && firstPrize !== null;

  const handleTeaser = (event: MouseEvent<HTMLAnchorElement>): void => {
    event.preventDefault();
    if (!isPreview) onPrizeTeaser();
  };

  return (
    <section aria-labelledby={id('campaign-title')} data-tone="dark" className="min-w-0 @4xl/page:col-span-2">
      <div className="relative isolate overflow-hidden rounded-xl bg-surface-2 text-foreground shadow-md">
        {coverSrc ? (
          <>
            <img src={coverSrc} alt="" className="absolute inset-0 -z-10 size-full object-cover" />
            <div
              aria-hidden="true"
              className="absolute inset-0 -z-10 bg-linear-to-b from-overlay/40 via-overlay/80 to-overlay/95 @4xl/page:bg-linear-to-r @4xl/page:from-overlay/95 @4xl/page:via-overlay/80 @4xl/page:to-overlay/40"
            />
          </>
        ) : (
          <BrandLogo
            variant="mark"
            alt=""
            className="pointer-events-none absolute right-5 top-5 -z-10 h-10"
          />
        )}
        {/* Phone (< 24rem of container): tighter padding and gaps so "Participar agora" fits the first screen. */}
        <div className="flex min-h-48 flex-col justify-end gap-3 p-3 @sm/page:gap-4 @sm/page:p-5 @4xl/page:min-h-60 @4xl/page:flex-row @4xl/page:items-end @4xl/page:justify-between @4xl/page:gap-8 @4xl/page:p-8">
          <div className="flex min-w-0 max-w-2xl flex-col gap-1.5 @sm/page:gap-2">
            <div className="flex flex-wrap items-center gap-2">
              <CampaignStatusBadge status={campaign.status} hideUnknown />
            </div>
            <h1
              id={id('campaign-title')}
              className="break-words font-display text-2xl font-bold @sm/page:text-3xl @4xl/page:text-4xl"
            >
              {campaign.title || (isPreview ? <span className="opacity-80">{t('campaignBuilder.preview.titlePlaceholder')}</span> : null)}
            </h1>
            {description && (
              <div>
                <p
                  ref={descriptionRef}
                  id={id('campaign-description')}
                  className={cn(
                    'max-w-prose whitespace-pre-line break-words text-sm @sm/page:text-base',
                    !descriptionExpanded && 'line-clamp-3',
                  )}
                >
                  {description}
                </p>
                {showsDescriptionToggle && (
                  <button
                    type="button"
                    aria-expanded={descriptionExpanded}
                    aria-controls={id('campaign-description')}
                    onClick={() => setDescriptionExpanded((open) => !open)}
                    // 44 px target kept; the negative margins only let it overlap the gaps around it.
                    className="-my-1.5 inline-flex min-h-11 items-center gap-1.5 rounded-sm text-sm font-semibold underline underline-offset-2 [--color-ring:var(--color-ring-inverse)] focus-ring"
                  >
                    {descriptionExpanded ? t('public.description_less') : t('public.description_more')}
                    <FontAwesomeIcon
                      icon={faChevronDown}
                      className={cn('text-xs transition-transform motion-reduce:transition-none', descriptionExpanded && 'rotate-180')}
                      aria-hidden="true"
                    />
                  </button>
                )}
              </div>
            )}
            {youtubeEmbed && (
              <div>
                <Button
                  variant="outline"
                  size="sm"
                  aria-haspopup="dialog"
                  leftIcon={<FontAwesomeIcon icon={faCirclePlay} aria-hidden="true" />}
                  onClick={() => { if (!isPreview) setVideoOpen(true); }}
                  className="[--color-ring:var(--color-ring-inverse)]"
                >
                  {t('public.watch_video')}
                </Button>
              </div>
            )}
            {showsTeaser && firstPrize && (
              <a
                href={`#${id('prizes')}`}
                onClick={handleTeaser}
                className="flex min-h-11 items-center gap-3 rounded-md bg-surface px-3 py-1.5 text-sm text-surface-foreground focus-ring [--color-ring:var(--color-ring-inverse)] @4xl/page:hidden"
              >
                <FontAwesomeIcon icon={faTrophy} className="text-accent" aria-hidden="true" />
                <span className="min-w-0 flex-1">
                  <span className="font-semibold">{t('public.prize_teaser', { title: firstPrize.title })}</span>
                  {prizes.length > 1 && (
                    <>
                      {' '}
                      <span className="text-muted-foreground">
                        {t('public.prize_teaser_more', { count: prizes.length - 1 })}
                      </span>
                    </>
                  )}
                </span>
                <FontAwesomeIcon icon={faArrowDown} className="text-xs text-muted-foreground" aria-hidden="true" />
              </a>
            )}
          </div>

          {countdown.show && (
            <div className="shrink-0 @4xl/page:w-80">
              <CountdownTimer
                variant="compact"
                endDate={campaign.endTime}
                startDate={countdown.startDate}
                ended={countdown.ended}
                participants={campaign.totalParticipants}
                headingId={id('countdown-title')}
              />
            </div>
          )}
        </div>
      </div>

      {youtubeEmbed && !isPreview && (
        <Modal
          open={videoOpen}
          onOpenChange={setVideoOpen}
          size="xl"
          title={t('public.video_title')}
          closeLabel={t('shared.close')}
        >
          {/* Mounted only while open: the YouTube player loads on demand (FR-004). */}
          {videoOpen && (
            <div className="aspect-video overflow-hidden rounded-md bg-surface-2">
              <iframe src={youtubeEmbed} title={t('public.video_title')} allowFullScreen className="size-full border-0" />
            </div>
          )}
        </Modal>
      )}
    </section>
  );
};

export default CampaignHero;
