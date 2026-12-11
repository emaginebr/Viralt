import { useState, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faCamera, faEye, faEyeSlash, faRankingStar, faTag, faTicket } from '@fortawesome/free-solid-svg-icons';
import { Input } from '../../../Components/ui/Input';
import { Textarea } from '../../../Components/ui/Textarea';
import { Select } from '../../../Components/ui/Select';
import { Button } from '../../../Components/ui/Button';
import { Radio, RadioGroup } from '../../../Components/ui/Radio';
import {
  ENTRY_TYPE_CONTEST, ENTRY_TYPE_COUPON, ENTRY_TYPE_DRAW, ENTRY_TYPE_LEADERBOARD, entryTypeKey, entryTypeName,
} from '../../../Components/CampaignStatusBadge';
import type { BuilderBasicValues, BuilderFieldSetter } from '../../../types/campaignBuilder';

/** 1 Sorteio, 2 Leaderboard, 3 Contest, 4 Cupom (see CampaignStatusBadge). */
const ENTRY_TYPE_OPTIONS = [
  { value: ENTRY_TYPE_DRAW, icon: faTicket },
  { value: ENTRY_TYPE_LEADERBOARD, icon: faRankingStar },
  { value: ENTRY_TYPE_CONTEST, icon: faCamera },
  { value: ENTRY_TYPE_COUPON, icon: faTag },
];

export const TIMEZONES = [
  'UTC',
  'America/New_York',
  'America/Chicago',
  'America/Denver',
  'America/Los_Angeles',
  'America/Sao_Paulo',
  'Europe/London',
  'Europe/Paris',
  'Asia/Tokyo',
];

export interface BasicStepProps {
  values: BuilderBasicValues;
  onChange: BuilderFieldSetter<BuilderBasicValues>;
  /** Shows the "title required" error (the review was reached without a title). */
  showTitleError: boolean;
  /** Feature 014: brand selector (`BrandPicker`), the first field of the step (brands.md §6). */
  brandPicker?: ReactNode;
}

/** Step 1 "Informações básicas": brand, title, description, campaign type, dates, timezone and password. */
const BasicStep = ({ values, onChange, showTitleError, brandPicker }: BasicStepProps) => {
  const { t } = useTranslation();
  const [showPassword, setShowPassword] = useState(false);

  return (
    <>
      {brandPicker}
      <Input
        label={t('campaignBuilder.basic.title')}
        required
        value={values.title}
        onChange={(e) => onChange('title', e.target.value)}
        placeholder={t('campaignBuilder.basic.titlePlaceholder')}
        error={!values.title && showTitleError ? t('campaignBuilder.basic.titleRequired') : undefined}
      />
      <Textarea
        label={t('campaignBuilder.basic.descriptionLabel')}
        rows={3}
        value={values.description}
        onChange={(e) => onChange('description', e.target.value)}
        placeholder={t('campaignBuilder.basic.descriptionPlaceholder')}
      />
      <RadioGroup legend={t('campaignBuilder.basic.entryType')}>
        {/* Never 4 columns: 2 from @xl/form keeps every title on one line (builder-layout.md §4.1). */}
        <div className="grid gap-3 @xl/form:grid-cols-2 [&>*]:min-w-0">
          {ENTRY_TYPE_OPTIONS.map((option) => (
            <Radio
              key={option.value}
              name="entryType"
              variant="card"
              value={option.value}
              checked={values.entryType === option.value}
              onChange={() => onChange('entryType', option.value)}
              icon={<FontAwesomeIcon icon={option.icon} />}
              label={t(entryTypeKey(option.value))}
              description={t(`campaignBuilder.basic.entryTypeHint.${entryTypeName(option.value)}`)}
            />
          ))}
        </div>
      </RadioGroup>
      <div className="grid gap-5 @lg/form:grid-cols-2">
        <Input
          type="datetime-local"
          label={t('campaignBuilder.basic.startDate')}
          value={values.startTime}
          onChange={(e) => onChange('startTime', e.target.value)}
        />
        <Input
          type="datetime-local"
          label={t('campaignBuilder.basic.endDate')}
          value={values.endTime}
          onChange={(e) => onChange('endTime', e.target.value)}
        />
      </div>
      <div className="grid gap-5 @xl/form:grid-cols-2 @3xl/form:grid-cols-[minmax(0,2fr)_minmax(0,1fr)_minmax(0,2fr)]">
        <Select
          wrapperClassName="@xl/form:col-span-2 @3xl/form:col-span-1"
          label={t('campaignBuilder.basic.timezone')}
          value={values.timezone}
          onChange={(e) => onChange('timezone', e.target.value)}
          options={[
            { value: '', label: t('campaignBuilder.basic.timezonePlaceholder') },
            ...TIMEZONES.map((tz) => ({ value: tz, label: tz })),
          ]}
        />
        <Input
          type="number"
          min={1}
          className="tabular-nums"
          label={t('campaignBuilder.basic.winnerCount')}
          value={values.winnerCount}
          onChange={(e) => onChange('winnerCount', parseInt(e.target.value, 10) || 1)}
        />
        <Input
          type={showPassword ? 'text' : 'password'}
          autoComplete="off"
          label={<>{t('campaignBuilder.basic.password')} <span className="font-normal text-muted-foreground">{t('shared.optional')}</span></>}
          hint={t('campaignBuilder.basic.passwordHint')}
          value={values.password}
          onChange={(e) => onChange('password', e.target.value)}
          rightAddon={
            <Button
              variant="outline"
              size="icon"
              aria-pressed={showPassword}
              aria-label={showPassword ? t('shared.hidePassword') : t('shared.showPassword')}
              onClick={() => setShowPassword((v) => !v)}
            >
              <FontAwesomeIcon icon={showPassword ? faEyeSlash : faEye} aria-hidden="true" />
            </Button>
          }
        />
      </div>
    </>
  );
};

export default BasicStep;
