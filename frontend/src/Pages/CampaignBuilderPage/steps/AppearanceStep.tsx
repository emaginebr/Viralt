import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faCircleCheck, faCircleInfo, faExpand, faPen, faPlus, faTableCells, faThumbtack, type IconDefinition,
} from '@fortawesome/free-solid-svg-icons';
import { Button } from '../../../Components/ui/Button';
import BrandLogoFrame from '../../../Components/BrandLogoFrame';
import { brandPageHref } from '../../../Services/brandTarget';
import type { CampaignBrandInfo } from '../../../types/brand';
import type { ImageValue } from '../../../types/image';
import NewTabLink from './NewTabLink';
import { Input } from '../../../Components/ui/Input';
import { Textarea } from '../../../Components/ui/Textarea';
import { ColorInput, type ColorContrastFeedback } from '../../../Components/ui/ColorInput';
import { ImageUpload } from '../../../Components/ui/ImageUpload';
import { Radio, RadioGroup } from '../../../Components/ui/Radio';
import { cn } from '../../../Components/ui/cn';
import { campaignThemeAttributes } from '../../../Components/campaignTheme';
import { cssImageUrl, overlayOpacityClass } from '../../../Components/CampaignBackground';
import { resolveImageSrc } from '../../../Services/imageUrl';
import { BG_IMAGE_MODE, BG_OVERLAY, type BgImageMode, type BgOverlay } from '../../../types/campaign';
import type { BuilderAppearanceValues, BuilderFieldSetter } from '../../../types/campaignBuilder';
import OptionalStepNote from './OptionalStepNote';

export interface AppearanceStepProps {
  values: BuilderAppearanceValues;
  /** Stable setter (an upload may end after the step unmounts and still set its image). */
  onChange: BuilderFieldSetter<BuilderAppearanceValues>;
  /** Image upload started/ended (the builder blocks saving while one is running, FR-014). */
  onUploadingChange?: (uploading: boolean) => void;
  /** Feature 014: brand of the campaign (its logo is the campaign logo); null = not chosen. */
  brand?: CampaignBrandInfo | null;
  /** Goes to the "Básico" step (no brand chosen yet). */
  onGoToBasic?: () => void;
}

/**
 * Logo of the campaign (feature 014, brands.md §7): read-only, from the brand, with "Editar marca"
 * in a new tab. A legacy campaign logo still wins until the campaign is saved without it (API rule).
 */
const BrandLogoBlock = ({
  brand, legacyLogo, onGoToBasic,
}: { brand: CampaignBrandInfo | null; legacyLogo: ImageValue | null; onGoToBasic?: () => void }) => {
  const { t } = useTranslation();
  const p = 'campaignBuilder.appearance';
  const legacySrc = legacyLogo ? resolveImageSrc(legacyLogo.url, legacyLogo.key) : null;

  if (!brand) {
    return (
      <div className="flex min-w-0 flex-col gap-2">
        <p className="text-sm font-semibold text-foreground">{t(`${p}.logo`)}</p>
        <div className="flex flex-col items-start gap-3 rounded-md border border-border bg-surface-2 p-4">
          <p className="text-sm text-muted-foreground">{t(`${p}.brandLogoNoBrand`)}</p>
          {onGoToBasic && (
            <Button variant="outline" size="sm" onClick={onGoToBasic}>
              {t('campaignBuilder.entries.goToBasic')}
            </Button>
          )}
        </div>
      </div>
    );
  }

  const src = legacySrc ?? brand.logoImageUrl;
  const text = legacySrc
    ? t(`${p}.brandLogoLegacy`, { brand: brand.name })
    : brand.logoImageUrl ? t(`${p}.brandLogo`, { brand: brand.name }) : t(`${p}.brandLogoMissing`, { brand: brand.name });
  const hasBrandLogo = !!brand.logoImageUrl;
  return (
    <div className="flex min-w-0 flex-col gap-2">
      <p className="text-sm font-semibold text-foreground">{t(`${p}.logo`)}</p>
      <div className="@container flex min-w-0 flex-col gap-3 rounded-md border border-border bg-surface-2 p-4 @sm:flex-row @sm:items-center">
        <BrandLogoFrame src={src} name={brand.name} size="lg" alt={src ? t(`${p}.brandLogoAlt`, { brand: brand.name }) : ''} />
        <div className="flex min-w-0 flex-1 flex-col items-start gap-2">
          <p className="text-sm text-foreground">{text}</p>
          <NewTabLink
            href={brandPageHref(brand.brandId)}
            variant="outline"
            icon={<FontAwesomeIcon icon={hasBrandLogo ? faPen : faPlus} aria-hidden="true" />}
          >
            {hasBrandLogo ? t('campaignBuilder.basic.brandEdit') : t(`${p}.brandLogoAdd`)}
          </NewTabLink>
        </div>
      </div>
    </div>
  );
};

/** Background modes (components.md §25): value, icon and i18n key. */
export const BG_MODE_OPTIONS: ReadonlyArray<{ value: BgImageMode; icon: IconDefinition; key: string }> = [
  { value: BG_IMAGE_MODE.COVER, icon: faExpand, key: 'cover' },
  { value: BG_IMAGE_MODE.TILE, icon: faTableCells, key: 'tile' },
  { value: BG_IMAGE_MODE.FIXED, icon: faThumbtack, key: 'fixed' },
];

/** Layer levels (components.md §25): value and i18n key. */
export const BG_OVERLAY_OPTIONS: ReadonlyArray<{ value: BgOverlay; key: string }> = [
  { value: BG_OVERLAY.NONE, key: 'none' },
  { value: BG_OVERLAY.LIGHT, key: 'light' },
  { value: BG_OVERLAY.MEDIUM, key: 'medium' },
  { value: BG_OVERLAY.STRONG, key: 'strong' },
];

const legendClasses = 'mb-3 text-sm font-semibold uppercase tracking-wide text-muted-foreground';

const overlayCardClasses = cn(
  'group flex min-h-11 cursor-pointer flex-col gap-2 rounded-md border border-input bg-background p-2',
  'transition-colors duration-150 hover:bg-surface-2',
  'has-[:checked]:border-primary has-[:checked]:bg-primary-subtle',
  'has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-offset-2 has-[:focus-visible]:outline-ring',
);

/**
 * Step "Aparência" (optional), docs/design/components.md §25: colors; images (logo, cover and
 * background by upload, no URL field) with the background mode and layer only when a background is
 * set; text (font and custom CSS).
 */
const AppearanceStep = ({ values, onChange, onUploadingChange, brand, onGoToBasic }: AppearanceStepProps) => {
  const { t, i18n } = useTranslation();
  const pickerLabel = (key: string) =>
    t('campaignBuilder.appearance.pickerLabel', { name: t(`campaignBuilder.appearance.${key}`) });

  /** Contrast feedback of the colors (components.md §15, tokens.md §8). */
  const describeContrast = (feedback: ColorContrastFeedback): string => {
    const ratio = feedback.ratio.toLocaleString(i18n.language, { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    if (feedback.kind === 'fill') {
      return feedback.accepted
        ? t('campaignBuilder.appearance.contrastOk', { ratio })
        : t('campaignBuilder.appearance.contrastLow', { ratio });
    }
    if (!feedback.accepted) return t('campaignBuilder.appearance.bgContrastLow', { ratio });
    return feedback.tone === 'light'
      ? t('campaignBuilder.appearance.bgToneLight')
      : t('campaignBuilder.appearance.bgToneDark');
  };

  const bgSrc = values.bgImage ? resolveImageSrc(values.bgImage.url, values.bgImage.key) : null;
  const hasBg = values.bgImage !== null;
  // The layer samples use the campaign tone and background color (same output as the page).
  const sampleTheme = campaignThemeAttributes(values.themePrimaryColor, values.themeBgColor);

  return (
    <>
      <OptionalStepNote>{t('campaignBuilder.optionalNote')}</OptionalStepNote>

      <fieldset className="min-w-0">
        <legend className={legendClasses}>{t('campaignBuilder.appearance.colorsTitle')}</legend>
        <div className="grid gap-5 @xl/form:grid-cols-2 @3xl/form:grid-cols-3">
          <ColorInput
            label={t('campaignBuilder.appearance.primaryColor')}
            pickerLabel={pickerLabel('primaryColor')}
            invalidMessage={t('campaignBuilder.appearance.invalidColor')}
            contrastMode="fill"
            describeContrast={describeContrast}
            value={values.themePrimaryColor}
            onChange={(value) => onChange('themePrimaryColor', value)}
          />
          <ColorInput
            label={t('campaignBuilder.appearance.secondaryColor')}
            pickerLabel={pickerLabel('secondaryColor')}
            invalidMessage={t('campaignBuilder.appearance.invalidColor')}
            contrastMode={null}
            value={values.themeSecondaryColor}
            onChange={(value) => onChange('themeSecondaryColor', value)}
          />
          <ColorInput
            label={t('campaignBuilder.appearance.backgroundColor')}
            pickerLabel={pickerLabel('backgroundColor')}
            invalidMessage={t('campaignBuilder.appearance.invalidColorOrEmpty')}
            contrastMode="background"
            describeContrast={describeContrast}
            className="@xl/form:col-span-2 @3xl/form:col-span-1"
            emptyLabel={t('campaignBuilder.appearance.brandDefault')}
            resetLabel={t('campaignBuilder.appearance.useBrandDefault')}
            hint={hasBg ? t('campaignBuilder.appearance.bgColorUnderImage') : undefined}
            value={values.themeBgColor}
            onChange={(value) => onChange('themeBgColor', value)}
          />
        </div>
      </fieldset>

      <fieldset className="flex min-w-0 flex-col gap-5">
        <legend className={legendClasses}>{t('campaignBuilder.appearance.imagesTitle')}</legend>
        <div className="grid gap-5 @xl/form:grid-cols-2">
          {/* Feature 014 (brands.md §7): the logo comes from the brand (read-only here). */}
          <BrandLogoBlock brand={brand ?? null} legacyLogo={values.logoImage} onGoToBasic={onGoToBasic} />
          <ImageUpload
            id="campaign-cover-image"
            label={t('campaignBuilder.appearance.cover')}
            hint={t('campaignBuilder.appearance.coverHint')}
            aspect="cover"
            value={values.topImage}
            onChange={(value) => onChange('topImage', value)}
            onUploadingChange={onUploadingChange}
          />
        </div>
        <ImageUpload
          id="campaign-bg-image"
          label={t('campaignBuilder.appearance.background')}
          hint={t('campaignBuilder.appearance.backgroundHint')}
          aspect="background"
          value={values.bgImage}
          onChange={(value) => onChange('bgImage', value)}
          onUploadingChange={onUploadingChange}
        />

        {/* Only with a background (§25); without it the values stay in the state (defaults 1/2). */}
        {hasBg && (
          <div className="flex flex-col gap-4 motion-safe:animate-fade-in" data-testid="bg-options">
            <div className="grid gap-5 @xl/form:grid-cols-2">
              <RadioGroup legend={t('campaignBuilder.appearance.bgModeLegend')}>
                <div className="flex flex-col gap-2">
                  {BG_MODE_OPTIONS.map((option) => (
                    <Radio
                      key={option.value}
                      id={`campaign-bg-mode-${option.key}`}
                      name="campaign-bg-mode"
                      variant="card"
                      value={option.value}
                      checked={values.bgImageMode === option.value}
                      onChange={() => onChange('bgImageMode', option.value)}
                      icon={<FontAwesomeIcon icon={option.icon} />}
                      label={t(`campaignBuilder.appearance.bgMode.${option.key}`)}
                      description={t(`campaignBuilder.appearance.bgMode.${option.key}Hint`)}
                    />
                  ))}
                </div>
              </RadioGroup>
              <RadioGroup legend={t('campaignBuilder.appearance.bgOverlayLegend')}>
                <div className="grid grid-cols-2 gap-2 @md/form:grid-cols-4 @xl/form:grid-cols-2">
                  {BG_OVERLAY_OPTIONS.map((option) => {
                    const layer = overlayOpacityClass(option.value);
                    return (
                      <label key={option.value} className={overlayCardClasses}>
                        <input
                          type="radio"
                          name="campaign-bg-overlay"
                          value={option.value}
                          checked={values.bgOverlay === option.value}
                          onChange={() => onChange('bgOverlay', option.value)}
                          className="sr-only"
                        />
                        <span
                          aria-hidden="true"
                          data-testid={`bg-overlay-sample-${option.key}`}
                          className="relative isolate block h-12 w-full overflow-hidden rounded-sm bg-background ring-1 ring-border"
                          {...sampleTheme}
                        >
                          {bgSrc && (
                            <span
                              className="absolute inset-0 -z-10 bg-cover bg-center"
                              style={{ backgroundImage: cssImageUrl(bgSrc) }}
                            />
                          )}
                          {layer && <span className={cn('absolute inset-0 bg-background', layer)} />}
                        </span>
                        <span className="flex items-center justify-between gap-1 text-sm font-semibold text-foreground">
                          {t(`campaignBuilder.appearance.bgOverlay.${option.key}`)}
                          <FontAwesomeIcon
                            icon={faCircleCheck}
                            aria-hidden="true"
                            className="hidden text-primary group-has-[:checked]:inline-block"
                          />
                        </span>
                      </label>
                    );
                  })}
                </div>
              </RadioGroup>
            </div>
            <p className="flex items-start gap-2 rounded-md bg-surface-2 p-3 text-sm text-muted-foreground">
              <FontAwesomeIcon icon={faCircleInfo} className="mt-0.5 text-info" aria-hidden="true" />
              {t('campaignBuilder.appearance.bgNote')}
            </p>
          </div>
        )}
      </fieldset>

      <fieldset className="min-w-0">
        <legend className={legendClasses}>{t('campaignBuilder.appearance.textTitle')}</legend>
        <div className="flex flex-col gap-5">
          <div className="grid gap-5 @xl/form:grid-cols-2">
            <Input
              label={t('campaignBuilder.appearance.font')}
              value={values.themeFont}
              onChange={(e) => onChange('themeFont', e.target.value)}
              placeholder={t('campaignBuilder.appearance.fontPlaceholder')}
            />
          </div>
          <Textarea
            label={t('campaignBuilder.appearance.customCss')}
            rows={5}
            className="font-mono text-sm"
            spellCheck={false}
            value={values.customCss}
            onChange={(e) => onChange('customCss', e.target.value)}
            placeholder="/* Custom CSS */"
          />
        </div>
      </fieldset>
    </>
  );
};

export default AppearanceStep;
