import { useCallback, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faEye, faMobileScreen } from '@fortawesome/free-solid-svg-icons';
import CampaignPageView from '../CampaignPageView';
import { brandLogoToneFor, campaignThemeAttributes } from '../campaignTheme';
import { MadeWithBrand } from '../BrandLogo';
import { Badge, Button, Modal, cn } from '../ui';
import type { CampaignPreviewModel } from '../../Services/campaignPreviewModel';
import { campaignLogoSrc } from '../../Services/imageUrl';
import CampaignBackground, { campaignBackgroundSrc } from '../CampaignBackground';
import { BG_IMAGE_MODE } from '../../types/campaign';

/** The preview shows "Fixa ao rolar" as "Cobrir": a note explains it (components.md §24.2). */
const showsFixedNote = (model: CampaignPreviewModel): boolean =>
  model.campaign.bgImageMode === BG_IMAGE_MODE.FIXED && !!campaignBackgroundSrc(model.campaign);

/** Marks the preview content `inert` (React 18 has no `inert` prop): no focus, no click, no a11y tree. */
const setInert = (node: HTMLElement | null): void => {
  node?.setAttribute('inert', '');
};

interface PreviewScreenProps {
  model: CampaignPreviewModel;
  idPrefix: string;
  className?: string;
}

/**
 * What the participant sees: a static copy of the public header plus `CampaignPageView` in
 * `preview` mode, with the campaign theme. Inert: nothing inside can be focused or clicked.
 */
const PreviewScreen = ({ model, idPrefix, className }: PreviewScreenProps) => {
  const { t } = useTranslation();
  const { campaign } = model;
  // Feature 015 (R7): the brand logo only; without it, the initial and the brand name.
  const logoSrc = campaignLogoSrc(campaign);
  const bgSrc = campaignBackgroundSrc(campaign);
  const hasBg = !!bgSrc;
  return (
    <div
      ref={setInert}
      data-testid="campaign-preview-content"
      className={cn('relative isolate bg-background text-foreground', className)}
      {...campaignThemeAttributes(model.themePrimaryColor, model.themeBgColor)}
    >
      {/* Same background as the page; "Fixa ao rolar" renders as "Cobrir" here (§24.2). */}
      <CampaignBackground imageUrl={bgSrc} mode={campaign.bgImageMode} overlay={campaign.bgOverlay} allowFixed={false} />
      <div className={cn('flex h-16 items-center gap-2 px-4', hasBg && 'border-b border-border bg-surface shadow-sm')}>
        {logoSrc ? (
          <img src={logoSrc} alt="" className="h-9 w-auto max-w-32 object-contain" />
        ) : (
          <span
            aria-hidden="true"
            className="grid size-9 shrink-0 place-items-center rounded-full bg-accent font-display text-lg font-bold text-accent-foreground"
          >
            {(campaign.title.charAt(0) || 'V').toUpperCase()}
          </span>
        )}
        {/* Feature 014 (brands.md §10.1): "por {marca}" under the title. */}
        <span className="flex min-w-0 flex-col">
          <span className="truncate font-display text-lg font-bold">{campaign.title}</span>
          {campaign.brand?.name && (
            <span className="truncate text-xs text-muted-foreground">{t('public.brand.by', { brand: campaign.brand.name })}</span>
          )}
        </span>
      </div>
      <div className="px-4 pb-10">
        <CampaignPageView
          mode="preview"
          idPrefix={idPrefix}
          campaign={model.campaign}
          prizes={model.prizes}
          entryMethods={model.entryMethods}
          entryStates={model.entryStates}
          participant={model.participant}
          leaderboard={model.leaderboard}
          pendingMandatory={model.pendingMandatory}
          campaignOpen={model.campaignOpen}
        />
      </div>
      <div className={cn('flex justify-center border-t border-border px-4 py-6', hasBg && 'bg-surface')}>
        <MadeWithBrand label={t('public.made_with')} tone={brandLogoToneFor(model.themeBgColor)} />
      </div>
    </div>
  );
};

/** Builder bands that show the side preview (docs/design/builder-layout.md §5). */
export type CampaignPreviewBand = 'medium' | 'wide';

export interface CampaignPreviewProps {
  model: CampaignPreviewModel;
  /**
   * `panel`: phone frame in the builder's side column, sticky (bands `medium` and `wide`).
   * `button`: "Ver preview" button that opens a full-screen modal (band `narrow`).
   */
  variant: 'panel' | 'button';
  /**
   * Panel only: `medium` renders the 375 px screen at 75 % (281 px), `wide` at 100 % (375 px).
   * Decided by the builder container width, never by the viewport.
   */
  band?: CampaignPreviewBand;
  /**
   * Note under the frame (and of the modal region). Default: the builder note ("Atualiza enquanto
   * você edita…" + where the text summary is); the campaign page passes its own (feature 015).
   */
  note?: string;
  className?: string;
}

const PANEL_FRAME: Record<CampaignPreviewBand, { frame: string; screen: string; zoom: string }> = {
  medium: { frame: 'rounded-[2rem] border-[10px]', screen: 'w-[281px]', zoom: '[zoom:0.75]' },
  wide: { frame: 'rounded-[2.5rem] border-[12px]', screen: 'w-[375px]', zoom: '[zoom:1]' },
};

const regionFocus =
  'focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring';

/**
 * Live preview of the public page while the campaign is being built (docs/design/entry-methods.md
 * §4, contracts/builder-ui.md §2). It renders the same `CampaignPageView` as `/c/:slug`, fed by
 * `buildPreviewModel` (form state in memory): no request and nothing saved.
 */
const CampaignPreview = ({ model, variant, band = 'wide', note, className }: CampaignPreviewProps) => {
  const { t } = useTranslation();
  const [open, setOpen] = useState(false);
  const openPreview = useCallback(() => setOpen(true), []);

  const regionLabel = t('campaignBuilder.preview.regionLabel');
  const fixedNote = showsFixedNote(model);

  if (variant === 'panel') {
    const size = PANEL_FRAME[band];
    return (
      <aside aria-labelledby="preview-title" data-band={band} className={cn('min-w-0', className)}>
        <div className="sticky top-24 flex flex-col gap-3">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <h2 id="preview-title" className="flex items-center gap-2 font-sans text-sm font-semibold">
              <FontAwesomeIcon icon={faMobileScreen} className="text-muted-foreground" aria-hidden="true" />
              {t('campaignBuilder.preview.title')}
            </h2>
            <Badge variant="neutral" icon={<FontAwesomeIcon icon={faEye} />}>{t('campaignBuilder.preview.readOnly')}</Badge>
          </div>
          <div className={cn('w-fit border-surface-2 bg-surface-2 shadow-lg ring-1 ring-border', size.frame)}>
            <div className="mx-auto mb-1.5 h-1.5 w-14 rounded-full bg-border" aria-hidden="true" />
            <div
              role="region"
              aria-label={regionLabel}
              aria-describedby="preview-note"
              tabIndex={0}
              className={cn(
                'h-[min(44rem,calc(100dvh-11rem))] overflow-y-auto overflow-x-hidden overscroll-contain rounded-[1.25rem] bg-background',
                size.screen,
                regionFocus,
              )}
            >
              {/* 375 logical px: 75 % in the `medium` band, 100 % in `wide` (builder-layout.md §5). */}
              <PreviewScreen model={model} idPrefix="preview-" className={cn('w-[375px]', size.zoom)} />
            </div>
          </div>
          <p id="preview-note" className="text-xs text-muted-foreground">
            {note ?? (
              <>
                {t('campaignBuilder.preview.note')}
                <span className="sr-only"> {t('campaignBuilder.preview.textSummary')}</span>
              </>
            )}
          </p>
          {fixedNote && <p className="text-xs text-muted-foreground">{t('campaignBuilder.preview.fixedNote')}</p>}
        </div>
      </aside>
    );
  }

  return (
    <>
      <Button
        variant="outline"
        aria-haspopup="dialog"
        onClick={openPreview}
        className={className}
        leftIcon={<FontAwesomeIcon icon={faMobileScreen} aria-hidden="true" />}
      >
        {t('campaignBuilder.preview.open')}
      </Button>
      <Modal
        open={open}
        onOpenChange={setOpen}
        size="full"
        title={t('campaignBuilder.preview.title')}
        description={t('campaignBuilder.preview.modalDescription')}
        closeLabel={t('shared.close')}
      >
        <div className="-mx-4 -my-4 min-h-full sm:bg-surface sm:py-6">
          <div className="sm:mx-auto sm:w-fit sm:rounded-[2.25rem] sm:border-[10px] sm:border-surface-2 sm:bg-surface-2 sm:shadow-lg sm:ring-1 sm:ring-border">
            <div
              role="region"
              aria-label={regionLabel}
              aria-describedby="preview-modal-note"
              tabIndex={0}
              className={cn(
                'bg-background sm:h-[calc(100dvh-10rem)] sm:w-[375px] sm:overflow-y-auto sm:overflow-x-hidden sm:overscroll-contain sm:rounded-[1.5rem]',
                regionFocus,
              )}
            >
              <PreviewScreen model={model} idPrefix="preview-modal-" className="w-full sm:w-[375px]" />
            </div>
          </div>
          <p id="preview-modal-note" className="sr-only">
            {note ?? `${t('campaignBuilder.preview.note')} ${t('campaignBuilder.preview.textSummary')}`}
          </p>
          {fixedNote && (
            <p className="px-4 pt-3 text-center text-xs text-muted-foreground sm:mx-auto sm:max-w-[375px]">
              {t('campaignBuilder.preview.fixedNote')}
            </p>
          )}
        </div>
      </Modal>
    </>
  );
};

export default CampaignPreview;
