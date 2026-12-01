import { useTranslation } from 'react-i18next';
import { Checkbox } from '../../../Components/ui/Checkbox';
import type { BuilderFieldSetter, BuilderLoginValues } from '../../../types/campaignBuilder';
import OptionalStepNote from './OptionalStepNote';

export interface LoginStepProps {
  values: BuilderLoginValues;
  onChange: BuilderFieldSetter<BuilderLoginValues>;
}

/**
 * Step "Login" (optional): which registration fields are required and whether the e-mail must be
 * confirmed. Default: name and e-mail required, no verification (contracts/builder-ui.md §1).
 */
const LoginStep = ({ values, onChange }: LoginStepProps) => {
  const { t } = useTranslation();

  return (
    <>
      <OptionalStepNote>{t('campaignBuilder.login.optionalNote')}</OptionalStepNote>
      <fieldset className="flex min-w-0 flex-col gap-1">
        <legend className="mb-1 text-sm font-semibold">{t('campaignBuilder.login.fieldsLegend')}</legend>
        <p className="mb-2 text-sm text-muted-foreground">{t('campaignBuilder.login.fieldsHint')}</p>
        {/* 3 columns only when the step card is wide (builder-layout.md §4.4). */}
        <div className="grid gap-1 @3xl/form:grid-cols-3 @3xl/form:gap-3 [&>*]:min-w-0">
          <Checkbox
            label={t('campaignBuilder.login.nameRequired')}
            description={t('campaignBuilder.login.nameRequiredHint')}
            checked={values.nameRequired}
            onChange={(e) => onChange('nameRequired', e.target.checked)}
          />
          <Checkbox
            label={t('campaignBuilder.login.emailRequired')}
            description={t('campaignBuilder.login.emailRequiredHint')}
            checked={values.emailRequired}
            onChange={(e) => onChange('emailRequired', e.target.checked)}
          />
          <Checkbox
            label={t('campaignBuilder.login.phoneRequired')}
            description={t('campaignBuilder.login.phoneRequiredHint')}
            checked={values.phoneRequired}
            onChange={(e) => onChange('phoneRequired', e.target.checked)}
          />
        </div>
      </fieldset>
      <fieldset className="flex min-w-0 flex-col gap-1 border-t border-border pt-5">
        <legend className="sr-only">{t('campaignBuilder.login.verificationLegend')}</legend>
        <h3 className="font-display text-lg font-bold" aria-hidden="true">{t('campaignBuilder.login.verificationLegend')}</h3>
        <Checkbox
          label={t('campaignBuilder.settings.requireEmailVerification')}
          description={t('campaignBuilder.settings.requireEmailVerificationHint')}
          checked={values.requireEmailVerification}
          onChange={(e) => onChange('requireEmailVerification', e.target.checked)}
        />
      </fieldset>
    </>
  );
};

export default LoginStep;
