import { useTranslation } from 'react-i18next';
import { Input } from '../../../Components/ui/Input';
import { Textarea } from '../../../Components/ui/Textarea';
import { ColorInput, type ColorContrastFeedback } from '../../../Components/ui/ColorInput';
import type { BuilderAppearanceValues, BuilderFieldSetter } from '../../../types/campaignBuilder';
import OptionalStepNote from './OptionalStepNote';

export interface AppearanceStepProps {
  values: BuilderAppearanceValues;
  onChange: BuilderFieldSetter<BuilderAppearanceValues>;
}

/** Step "Aparência" (optional): colors, font, logo and custom CSS. */
const AppearanceStep = ({ values, onChange }: AppearanceStepProps) => {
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

  return (
    <>
      <OptionalStepNote>{t('campaignBuilder.optionalNote')}</OptionalStepNote>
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
          value={values.themeBgColor}
          onChange={(value) => onChange('themeBgColor', value)}
        />
      </div>
      <div className="grid gap-5 @xl/form:grid-cols-2">
        <Input
          label={t('campaignBuilder.appearance.font')}
          value={values.themeFont}
          onChange={(e) => onChange('themeFont', e.target.value)}
          placeholder={t('campaignBuilder.appearance.fontPlaceholder')}
        />
        <Input
          type="url"
          label={t('campaignBuilder.appearance.logo')}
          value={values.logoImage}
          onChange={(e) => onChange('logoImage', e.target.value)}
          placeholder="https://example.com/logo.png"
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
    </>
  );
};

export default AppearanceStep;
