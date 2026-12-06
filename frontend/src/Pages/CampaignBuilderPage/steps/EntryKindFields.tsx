import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faEye, faEyeSlash, faLink } from '@fortawesome/free-solid-svg-icons';
import { Button, Input, Textarea } from '../../../Components/ui';
import { ENTRY_ACTION_TYPE, getEntryAction } from '../../../Services/entryActionCatalog';
import {
  ENTRY_CODE_MAX_LENGTH, ENTRY_EVENT_TITLE_MAX_LENGTH, ENTRY_INSTRUCTIONS_MAX_LENGTH, ENTRY_NETWORK_MAX_LENGTH,
  ENTRY_QUESTION_MAX_LENGTH, type EntryMethodField,
} from '../../../Services/entryMethodValidation';
import { resolveCampaignTimezone } from '../../../Services/entryMethodState';
import { formatInstant } from '../../../Services/calendarLinks';
import { parseUtcDate } from '../../../Services/apiHelpers';
import type { EntryMethodFormItem } from '../../../types/campaignEntry';

/** Campaign data shown in the hints of the "Adicionar à agenda" fields. */
export interface EntryStepCampaign {
  title: string;
  /** `basic.endTime` (`datetime-local` value) */
  endTime: string;
  /** `basic.timezone` (IANA id; empty = America/Sao_Paulo) */
  timezone: string;
}

export interface EntryKindFieldsProps {
  item: EntryMethodFormItem;
  campaign?: EntryStepCampaign;
  fieldId: (field: EntryMethodField) => string;
  errorText: (field: EntryMethodField) => string | undefined;
  update: (patch: Partial<EntryMethodFormItem>) => void;
  markTouched: (field: EntryMethodField) => void;
}

/**
 * Type-specific fields of a task in the "Como pontuar" step (docs/design/entry-methods.md §9.4 and
 * components.md §28): the link of the level 1 actions, or the fields of the answer actions (6, 7, 8,
 * 22 and 49). Each one has a label, a hint and its error.
 */
const EntryKindFields = ({ item, campaign, fieldId, errorText, update, markTouched }: EntryKindFieldsProps) => {
  const { t, i18n } = useTranslation();
  /** The secret code always starts hidden, also when editing a saved task (§28.2). */
  const [showCode, setShowCode] = useState(false);
  const action = getEntryAction(item.entryType);
  const kind = action?.kind ?? null;
  const p = 'campaignBuilder.entries.fields';

  const urlInput = (optional: boolean) => {
    const isVisitPage = item.entryType === ENTRY_ACTION_TYPE.VISIT_PAGE;
    const cta = action?.ctaKey ? t(action.ctaKey) : '';
    const label = optional ? t(`${p}.optionalLink`) : isVisitPage ? t(`${p}.targetUrl`) : t(`${p}.link`);
    const hint = optional
      ? t(`${p}.optionalLinkHint`)
      : isVisitPage ? t(`${p}.targetUrlHint`) : t(`${p}.linkHint`, { cta });
    const placeholder = optional || isVisitPage || !action
      ? t(`${p}.targetUrlPlaceholder`)
      : t(`entryActions.${action.key}.urlPlaceholder`);
    return (
      <Input
        id={fieldId('targetUrl')}
        type="url"
        inputMode="url"
        autoComplete="url"
        className="font-mono"
        label={label}
        hint={hint}
        placeholder={placeholder}
        required={!optional}
        leftAddon={<FontAwesomeIcon icon={faLink} aria-hidden="true" />}
        value={item.targetUrl}
        error={errorText('targetUrl')}
        onChange={(e) => update({ targetUrl: e.target.value })}
        onBlur={() => markTouched('targetUrl')}
      />
    );
  };

  switch (kind) {
    case 'link':
      return urlInput(false);

    case 'custom':
      return (
        <>
          <Textarea
            id={fieldId('instructions')}
            rows={3}
            maxLength={ENTRY_INSTRUCTIONS_MAX_LENGTH}
            showCount
            required
            label={t(`${p}.instructions`)}
            hint={t(`${p}.instructionsHint`)}
            placeholder={t(`${p}.instructionsPlaceholder`)}
            value={item.instructions ?? ''}
            error={errorText('instructions')}
            onChange={(e) => update({ instructions: e.target.value })}
            onBlur={() => markTouched('instructions')}
          />
          {urlInput(true)}
        </>
      );

    case 'question':
      return (
        <Textarea
          id={fieldId('entryLabel')}
          rows={2}
          maxLength={ENTRY_QUESTION_MAX_LENGTH}
          showCount
          required
          label={t(`${p}.question`)}
          hint={t(`${p}.questionHint`)}
          placeholder={t(`${p}.questionPlaceholder`)}
          value={item.entryLabel ?? ''}
          error={errorText('entryLabel')}
          onChange={(e) => update({ entryLabel: e.target.value })}
          onBlur={() => markTouched('entryLabel')}
        />
      );

    case 'secretCode': {
      const codeId = fieldId('entryValue');
      return (
        <>
          <Input
            id={codeId}
            // Masked like a password, without the browser's "save password" (§28.2).
            type={showCode ? 'text' : 'password'}
            required
            maxLength={ENTRY_CODE_MAX_LENGTH}
            autoComplete="off"
            autoCapitalize="off"
            autoCorrect="off"
            spellCheck={false}
            data-1p-ignore=""
            data-lpignore="true"
            data-form-type="other"
            className="font-mono tracking-wide focus-visible:z-10"
            label={t(`${p}.code`)}
            hint={t(`${p}.codeHint`)}
            value={item.entryValue ?? ''}
            error={errorText('entryValue')}
            onChange={(e) => update({ entryValue: e.target.value })}
            onBlur={(e) => {
              // Spaces at the ends are trimmed (the API refuses them), without an error.
              const trimmed = e.target.value.trim();
              if (trimmed !== e.target.value) update({ entryValue: trimmed });
              markTouched('entryValue');
            }}
            rightAddon={(
              <Button
                variant="outline"
                aria-controls={codeId}
                className="min-w-28 focus-visible:z-10"
                leftIcon={<FontAwesomeIcon icon={showCode ? faEyeSlash : faEye} aria-hidden="true" />}
                onClick={() => setShowCode((value) => !value)}
              >
                {showCode ? t(`${p}.codeHide`) : t(`${p}.codeShow`)}
                <span className="sr-only"> {t(`${p}.codeToggleSuffix`)}</span>
              </Button>
            )}
          />
          <Textarea
            id={fieldId('instructions')}
            rows={2}
            maxLength={ENTRY_INSTRUCTIONS_MAX_LENGTH}
            label={t(`${p}.codeTip`)}
            hint={t(`${p}.codeTipHint`)}
            value={item.instructions ?? ''}
            error={errorText('instructions')}
            onChange={(e) => update({ instructions: e.target.value })}
            onBlur={() => markTouched('instructions')}
          />
        </>
      );
    }

    case 'wallet':
      return (
        <Input
          id={fieldId('entryLabel')}
          maxLength={ENTRY_NETWORK_MAX_LENGTH}
          label={t(`${p}.network`)}
          hint={t(`${p}.networkHint`)}
          placeholder={t(`${p}.networkPlaceholder`)}
          value={item.entryLabel ?? ''}
          error={errorText('entryLabel')}
          onChange={(e) => update({ entryLabel: e.target.value })}
          onBlur={() => markTouched('entryLabel')}
        />
      );

    case 'calendar': {
      const timezone = resolveCampaignTimezone(campaign?.timezone);
      const campaignEnd = (campaign?.endTime ?? '').trim();
      // The campaign dates are kept as typed: shown with the same digits (read as UTC).
      const endInstant = parseUtcDate(campaignEnd || null);
      const endHint = Number.isNaN(endInstant)
        ? (campaign ? t(`${p}.eventEndHintNoEnd`) : undefined)
        : t(`${p}.eventEndHint`, { date: formatInstant(endInstant, 'UTC', i18n.language) });
      return (
        <>
          <Input
            id={fieldId('entryLabel')}
            maxLength={ENTRY_EVENT_TITLE_MAX_LENGTH}
            label={t(`${p}.eventTitle`)}
            hint={t(`${p}.eventTitleHint`)}
            placeholder={campaign?.title.trim() || undefined}
            value={item.entryLabel ?? ''}
            error={errorText('entryLabel')}
            onChange={(e) => update({ entryLabel: e.target.value })}
            onBlur={() => markTouched('entryLabel')}
          />
          <div className="grid gap-5 @md/form:grid-cols-2">
            <Input
              id={fieldId('eventStartAt')}
              type="datetime-local"
              label={t(`${p}.eventStart`)}
              hint={t(`${p}.eventStartHint`, { timezone })}
              value={item.eventStartAt ?? ''}
              error={errorText('eventStartAt')}
              onChange={(e) => update({ eventStartAt: e.target.value })}
              onBlur={() => markTouched('eventStartAt')}
            />
            <Input
              id={fieldId('eventEndAt')}
              type="datetime-local"
              label={t(`${p}.eventEnd`)}
              hint={endHint}
              value={item.eventEndAt ?? ''}
              error={errorText('eventEndAt')}
              onChange={(e) => update({ eventEndAt: e.target.value })}
              onBlur={() => markTouched('eventEndAt')}
            />
          </div>
        </>
      );
    }

    default:
      return null;
  }
};

export default EntryKindFields;
