import { useState, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faCircleInfo, faEnvelopeCircleCheck, faEye, faEyeSlash, faFileCsv, faLink, faPaperPlane, faTriangleExclamation,
  faUserCheck, type IconDefinition,
} from '@fortawesome/free-solid-svg-icons';
import { Button, Input, Textarea, textLinkClasses } from '../../../Components/ui';
import {
  EMAIL_INVITE_LIMIT_MAX, EMAIL_INVITE_LIMIT_MIN, ENTRY_ACTION_TYPE, getEntryAction,
} from '../../../Services/entryActionCatalog';
import {
  ENTRY_CODE_MAX_LENGTH, ENTRY_CONSENT_MAX_LENGTH, ENTRY_EVENT_TITLE_MAX_LENGTH, ENTRY_INSTRUCTIONS_MAX_LENGTH,
  ENTRY_NETWORK_MAX_LENGTH, ENTRY_ORDER_LABEL_MAX_LENGTH, ENTRY_QUESTION_MAX_LENGTH, MIN_PREVIOUS_CAMPAIGNS_MAX,
  MIN_PREVIOUS_CAMPAIGNS_MIN, REFERRAL_LIMIT_MAX, REFERRAL_LIMIT_MIN, type EntryMethodField,
} from '../../../Services/entryMethodValidation';
import SurveyEditor from './SurveyEditor';
import InstagramFields from './InstagramFields';
import { resolveCampaignTimezone } from '../../../Services/entryMethodState';
import { formatInstant } from '../../../Services/calendarLinks';
import { parseUtcDate } from '../../../Services/apiHelpers';
import type { EntryMethodFormItem } from '../../../types/campaignEntry';
import type { EntryBrandState } from '../../../Services/brandTarget';
import BrandTargetField, { contentLinkHint } from './BrandTargetField';

/** Campaign data shown in the hints of the "Adicionar à agenda" fields. */
export interface EntryStepCampaign {
  title: string;
  /** `basic.endTime` (`datetime-local` value) */
  endTime: string;
  /** `basic.timezone` (IANA id; empty = America/Sao_Paulo) */
  timezone: string;
  /** Saved campaign id (the moderation note links to its "Envios" tab); null for a new campaign */
  campaignId?: number | null;
  /**
   * "E-mail obrigatório" of the Login step (feature 010): off → the "Confirmar e-mail" task warns
   * that participants without e-mail cannot do it. Unknown (undefined) → no warning.
   */
  emailRequired?: boolean;
}

export interface EntryKindFieldsProps {
  item: EntryMethodFormItem;
  campaign?: EntryStepCampaign;
  fieldId: (field: EntryMethodField) => string;
  errorText: (field: EntryMethodField) => string | undefined;
  update: (patch: Partial<EntryMethodFormItem>) => void;
  markTouched: (field: EntryMethodField) => void;
  /** Polite announcement of the step (survey editor: added, moved, removed). */
  announce?: (message: string) => void;
  /**
   * Feature 014: brand of the campaign. With it, the link of the tasks follows the brand
   * ("Perfil da marca" × "Link de conteúdo", brands.md §9); without it, the free link as before.
   */
  brand?: EntryBrandState;
}

/** Number field: empty → `null` (no value), anything else → number (NaN when not a number). */
const parseOptionalNumber = (value: string): number | null => (value.trim() === '' ? null : Number(value));

const optionalNumberValue = (value: number | null | undefined): number | string =>
  (typeof value === 'number' && Number.isFinite(value) ? value : '');

/** Information note of the builder (`bg-surface-2` + icon), §10.1. */
const FieldNote = ({ icon, children }: { icon: IconDefinition; children: ReactNode }) => (
  <p className="flex items-start gap-2 rounded-md bg-surface-2 px-3 py-2.5 text-sm text-foreground">
    <FontAwesomeIcon icon={icon} className="mt-0.5 text-muted-foreground" aria-hidden="true" />
    <span>{children}</span>
  </p>
);

/**
 * Type-specific fields of a task in the "Como pontuar" step (docs/design/entry-methods.md §9.4 and
 * components.md §28): the link of the level 1 actions, or the fields of the answer actions (6, 7, 8,
 * 22 and 49). Each one has a label, a hint and its error.
 */
const EntryKindFields = ({
  item, campaign, fieldId, errorText, update, markTouched, announce, brand,
}: EntryKindFieldsProps) => {
  const { t, i18n } = useTranslation();
  /** The secret code always starts hidden, also when editing a saved task (§28.2). */
  const [showCode, setShowCode] = useState(false);
  const action = getEntryAction(item.entryType);
  const kind = action?.kind ?? null;
  const p = 'campaignBuilder.entries.fields';

  const urlInput = (optional: boolean, brandHint: string | null = null) => {
    const isVisitPage = item.entryType === ENTRY_ACTION_TYPE.VISIT_PAGE;
    const cta = action?.ctaKey ? t(action.ctaKey) : '';
    const label = optional ? t(`${p}.optionalLink`) : isVisitPage ? t(`${p}.targetUrl`) : t(`${p}.link`);
    // Feature 014: with a brand, the hint says where the link must come from.
    const hint = brandHint ?? (optional
      ? t(`${p}.optionalLinkHint`)
      : isVisitPage ? t(`${p}.targetUrlHint`) : t(`${p}.linkHint`, { cta }));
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
      if (brand) {
        return (
          <BrandTargetField
            item={item}
            state={brand}
            fieldId={fieldId}
            errorText={errorText}
            update={update}
            renderContentInput={(hint) => urlInput(false, hint)}
          />
        );
      }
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
          {urlInput(true, brand ? contentLinkHint(t, item, brand) : null)}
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

    case 'referral':
      return (
        <>
          <Input
            id={fieldId('referralLimit')}
            type="number"
            min={REFERRAL_LIMIT_MIN}
            max={REFERRAL_LIMIT_MAX}
            step={1}
            inputMode="numeric"
            className="tabular-nums"
            wrapperClassName="@md/form:max-w-72"
            label={t(`${p}.referralLimit`)}
            hint={t(`${p}.referralLimitHint`)}
            placeholder={t(`${p}.referralLimitPlaceholder`)}
            rightAddon={t(`${p}.referralLimitAddon`)}
            value={optionalNumberValue(item.referralLimit)}
            error={errorText('referralLimit')}
            onChange={(e) => update({ referralLimit: parseOptionalNumber(e.target.value) })}
            onBlur={() => markTouched('referralLimit')}
          />
          <FieldNote icon={faCircleInfo}>{t(`${p}.referralNote`)}</FieldNote>
        </>
      );

    case 'emailInvite':
      // Feature 010: `referralLimit` reused as "Convites que pontuam" (1–20, empty = 20).
      return (
        <>
          <Input
            id={fieldId('referralLimit')}
            type="number"
            min={EMAIL_INVITE_LIMIT_MIN}
            max={EMAIL_INVITE_LIMIT_MAX}
            step={1}
            inputMode="numeric"
            className="tabular-nums"
            wrapperClassName="@md/form:max-w-72"
            label={t(`${p}.inviteLimit`)}
            hint={t(`${p}.inviteLimitHint`)}
            placeholder={String(EMAIL_INVITE_LIMIT_MAX)}
            rightAddon={t(`${p}.inviteLimitAddon`, { count: item.referralLimit === 1 ? 1 : 2 })}
            value={optionalNumberValue(item.referralLimit)}
            error={errorText('referralLimit')}
            onChange={(e) => update({ referralLimit: parseOptionalNumber(e.target.value) })}
            onBlur={() => markTouched('referralLimit')}
          />
          <FieldNote icon={faPaperPlane}>{t(`${p}.emailInviteNote`)}</FieldNote>
        </>
      );

    case 'confirmEmail':
      // Feature 010: no own field, only the explanation (+ the warning when the e-mail is optional).
      return (
        <>
          <FieldNote icon={faEnvelopeCircleCheck}>{t(`${p}.confirmEmailNote`)}</FieldNote>
          {campaign?.emailRequired === false && (
            <p className="flex items-start gap-2 rounded-md bg-warning-subtle px-3 py-2.5 text-sm text-foreground">
              <FontAwesomeIcon icon={faTriangleExclamation} className="mt-0.5 text-warning" aria-hidden="true" />
              <span>{t(`${p}.confirmEmailNeedsEmail`)}</span>
            </p>
          )}
        </>
      );

    case 'newsletter':
      return (
        <>
          <Textarea
            id={fieldId('entryLabel')}
            rows={2}
            maxLength={ENTRY_CONSENT_MAX_LENGTH}
            showCount
            required
            label={t(`${p}.consentText`)}
            hint={t(`${p}.consentTextHint`)}
            placeholder={t(`${p}.consentTextPlaceholder`)}
            value={item.entryLabel ?? ''}
            error={errorText('entryLabel')}
            onChange={(e) => update({ entryLabel: e.target.value })}
            onBlur={() => markTouched('entryLabel')}
          />
          <FieldNote icon={faFileCsv}>{t(`${p}.newsletterNote`)}</FieldNote>
        </>
      );

    case 'upload':
    case 'purchase': {
      const isPurchase = kind === 'purchase';
      const campaignId = campaign?.campaignId ?? null;
      // "Participantes › Envios" becomes a link once the campaign exists (§10.1).
      const moderationNote = (
        <>
          {t(`${p}.moderationNote`)}
          {campaignId && (
            <>
              {' '}
              <Link to={`/campaigns/${campaignId}/participants?tab=envios`} className={textLinkClasses}>
                {t(`${p}.moderationLink`)}
              </Link>
            </>
          )}
        </>
      );
      return (
        <>
          <Textarea
            id={fieldId('instructions')}
            rows={isPurchase ? 2 : 3}
            maxLength={ENTRY_INSTRUCTIONS_MAX_LENGTH}
            showCount
            required={!isPurchase}
            label={t(isPurchase ? `${p}.purchaseInstructions` : `${p}.uploadWhat`)}
            hint={t(isPurchase ? `${p}.purchaseInstructionsHint` : `${p}.uploadWhatHint`)}
            placeholder={t(isPurchase ? `${p}.purchaseInstructionsPlaceholder` : `${p}.uploadWhatPlaceholder`)}
            value={item.instructions ?? ''}
            error={errorText('instructions')}
            onChange={(e) => update({ instructions: e.target.value })}
            onBlur={() => markTouched('instructions')}
          />
          {isPurchase && (
            <Input
              id={fieldId('entryLabel')}
              maxLength={ENTRY_ORDER_LABEL_MAX_LENGTH}
              label={t(`${p}.orderLabel`)}
              hint={t(`${p}.orderLabelHint`)}
              placeholder={t(`${p}.orderLabelPlaceholder`)}
              value={item.entryLabel ?? ''}
              error={errorText('entryLabel')}
              onChange={(e) => update({ entryLabel: e.target.value })}
              onBlur={() => markTouched('entryLabel')}
            />
          )}
          <FieldNote icon={faUserCheck}>{moderationNote}</FieldNote>
        </>
      );
    }

    case 'survey':
      return (
        <>
          <Textarea
            id={fieldId('instructions')}
            rows={2}
            maxLength={ENTRY_INSTRUCTIONS_MAX_LENGTH}
            showCount
            label={t(`${p}.surveyIntro`)}
            hint={t(`${p}.surveyIntroHint`)}
            value={item.instructions ?? ''}
            error={errorText('instructions')}
            onChange={(e) => update({ instructions: e.target.value })}
            onBlur={() => markTouched('instructions')}
          />
          <SurveyEditor
            idPrefix={fieldId('survey').replace(/-survey-title$/, '-sv')}
            titleId={fieldId('survey')}
            survey={item.survey ?? { questions: [] }}
            showErrors={!!errorText('survey')}
            saved={!!item.entryId}
            onChange={(survey) => update({ survey })}
            announce={announce}
          />
        </>
      );

    case 'loyalty': {
      const min = item.minPreviousCampaigns;
      return (
        <Input
          id={fieldId('minPreviousCampaigns')}
          type="number"
          min={MIN_PREVIOUS_CAMPAIGNS_MIN}
          max={MIN_PREVIOUS_CAMPAIGNS_MAX}
          step={1}
          inputMode="numeric"
          required
          className="tabular-nums"
          wrapperClassName="@md/form:max-w-72"
          label={t(`${p}.minPreviousCampaigns`)}
          hint={t(`${p}.minPreviousCampaignsHint`)}
          rightAddon={t(`${p}.minPreviousCampaignsAddon`, { count: typeof min === 'number' && Number.isFinite(min) ? min : 2 })}
          value={optionalNumberValue(min)}
          error={errorText('minPreviousCampaigns')}
          onChange={(e) => update({ minPreviousCampaigns: parseOptionalNumber(e.target.value) })}
          onBlur={() => markTouched('minPreviousCampaigns')}
        />
      );
    }

    case 'instagram':
      // Feature 011 (entry-methods.md §12): profile/post and the own fields of each type.
      return (
        <InstagramFields
          item={item}
          fieldId={fieldId}
          errorText={errorText}
          update={update}
          markTouched={markTouched}
          announce={announce}
          brand={brand}
        />
      );

    default:
      return null;
  }
};

export default EntryKindFields;
