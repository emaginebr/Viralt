import { useTranslation } from 'react-i18next';
import { Input } from '../../../Components/ui/Input';
import { Textarea } from '../../../Components/ui/Textarea';
import { Checkbox } from '../../../Components/ui/Checkbox';
import type { BuilderFieldSetter, BuilderSettingsValues } from '../../../types/campaignBuilder';
import OptionalStepNote from './OptionalStepNote';

export interface SettingsStepProps {
  values: BuilderSettingsValues;
  onChange: BuilderFieldSetter<BuilderSettingsValues>;
}

/** Step "Configurações" (optional): terms, redirect, protection, welcome e-mail and tracking. */
const SettingsStep = ({ values, onChange }: SettingsStepProps) => {
  const { t } = useTranslation();

  return (
    <>
      <OptionalStepNote>{t('campaignBuilder.optionalNote')}</OptionalStepNote>
      {/* URLs side by side only from @2xl/form: each one needs ≥ 300 px (builder-layout.md §4.6). */}
      <div className="grid gap-5 @2xl/form:grid-cols-2">
        <Input
          type="url"
          label={t('campaignBuilder.settings.termsUrl')}
          value={values.termsUrl}
          onChange={(e) => onChange('termsUrl', e.target.value)}
          placeholder="https://example.com/terms"
        />
        <Input
          type="url"
          label={t('campaignBuilder.settings.redirectUrl')}
          value={values.redirectUrl}
          onChange={(e) => onChange('redirectUrl', e.target.value)}
          placeholder="https://example.com/thanks"
        />
      </div>
      <Input
        label={t('campaignBuilder.settings.geoCountries')}
        hint={t('campaignBuilder.settings.geoCountriesHint')}
        value={values.geoCountries}
        onChange={(e) => onChange('geoCountries', e.target.value)}
        placeholder="US, BR, GB"
      />
      <fieldset className="flex min-w-0 flex-col">
        <legend className="mb-1 text-sm font-semibold">{t('campaignBuilder.settings.protection')}</legend>
        <Checkbox
          label={t('campaignBuilder.settings.blockVpn')}
          description={t('campaignBuilder.settings.blockVpnHint')}
          checked={values.blockVpn}
          onChange={(e) => onChange('blockVpn', e.target.checked)}
        />
      </fieldset>

      <fieldset className="flex min-w-0 flex-col gap-4 border-t border-border pt-5">
        <legend className="sr-only">{t('campaignBuilder.settings.welcomeEmail')}</legend>
        <h3 className="font-display text-lg font-bold" aria-hidden="true">{t('campaignBuilder.settings.welcomeEmail')}</h3>
        <Checkbox
          label={t('campaignBuilder.settings.enableWelcomeEmail')}
          checked={values.welcomeEmailEnabled}
          onChange={(e) => onChange('welcomeEmailEnabled', e.target.checked)}
        />
        {values.welcomeEmailEnabled && (
          <>
            <Input
              label={t('campaignBuilder.settings.subject')}
              value={values.welcomeEmailSubject}
              onChange={(e) => onChange('welcomeEmailSubject', e.target.value)}
            />
            <Textarea
              label={t('campaignBuilder.settings.body')}
              rows={4}
              value={values.welcomeEmailBody}
              onChange={(e) => onChange('welcomeEmailBody', e.target.value)}
            />
          </>
        )}
      </fieldset>

      <fieldset className="flex min-w-0 flex-col gap-4 border-t border-border pt-5">
        <legend className="sr-only">{t('campaignBuilder.settings.tracking')}</legend>
        <h3 className="font-display text-lg font-bold" aria-hidden="true">{t('campaignBuilder.settings.tracking')}</h3>
        <div className="grid gap-5 @xl/form:grid-cols-2">
          <Input
            label={t('campaignBuilder.settings.gaTrackingId')}
            className="font-mono"
            value={values.gaTrackingId}
            onChange={(e) => onChange('gaTrackingId', e.target.value)}
            placeholder="G-XXXXXXXXXX"
          />
          <Input
            label={t('campaignBuilder.settings.fbPixelId')}
            className="font-mono"
            value={values.fbPixelId}
            onChange={(e) => onChange('fbPixelId', e.target.value)}
          />
          <Input
            label={t('campaignBuilder.settings.tiktokPixelId')}
            className="font-mono"
            value={values.tiktokPixelId}
            onChange={(e) => onChange('tiktokPixelId', e.target.value)}
          />
          <Input
            label={t('campaignBuilder.settings.gtmId')}
            className="font-mono"
            value={values.gtmId}
            onChange={(e) => onChange('gtmId', e.target.value)}
            placeholder="GTM-XXXXXXX"
          />
        </div>
      </fieldset>
    </>
  );
};

export default SettingsStep;
