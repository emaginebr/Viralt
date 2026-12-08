import type { TFunction } from 'i18next';
import { ENTRY_ACTION_TYPE, INSTAGRAM_POST_TYPES, getEntryActionKind } from '../../../Services/entryActionCatalog';
import { validateInstagramFields, validateSurvey } from '../../../Services/entryMethodValidation';
import { instagramHandleLabel, normalizeHashtags } from '../../../Services/instagram';
import type { EntryMethodFormItem } from '../../../types/campaignEntry';

/** Extra of the collapsed summary of a level 3 task; `missing` marks a required datum not set. */
export interface EntrySummaryExtra {
  text: string;
  missing: boolean;
}

const P = 'campaignBuilder.entries';

/**
 * Own datum of the level 3 actions in the collapsed summary and in the review
 * (docs/design/entry-methods.md §10.8). `null` for the other kinds.
 */
export const level3SummaryExtra = (item: EntryMethodFormItem, t: TFunction): EntrySummaryExtra | null => {
  const label = (item.entryLabel ?? '').trim();
  const instructions = (item.instructions ?? '').trim();
  switch (getEntryActionKind(item.entryType)) {
    case 'referral': {
      const limit = item.referralLimit;
      if (limit === null || limit === undefined || !Number.isFinite(limit)) {
        return { text: t(`${P}.summaryReferralNoLimit`), missing: false };
      }
      return { text: t(`${P}.summaryReferralLimit`, { count: limit }), missing: false };
    }
    case 'newsletter':
      return label ? { text: label, missing: false } : { text: t(`${P}.summaryConsentMissing`), missing: true };
    case 'upload':
      return instructions ? { text: instructions, missing: false } : { text: t(`${P}.summaryUploadMissing`), missing: true };
    case 'purchase':
      return { text: t(label ? `${P}.summaryPurchaseOrder` : `${P}.summaryPurchase`), missing: false };
    case 'survey': {
      const count = item.survey?.questions.length ?? 0;
      if (count === 0) return { text: t(`${P}.summarySurveyEmpty`), missing: true };
      const errors = validateSurvey(item.survey);
      if (errors.survey || Object.keys(errors.questions).length > 0) {
        return { text: t(`${P}.summarySurveyErrors`, { count }), missing: true };
      }
      return { text: t(`${P}.summarySurvey`, { count }), missing: false };
    }
    case 'loyalty': {
      const min = Number.isFinite(item.minPreviousCampaigns) ? (item.minPreviousCampaigns as number) : 1;
      return { text: t(`${P}.summaryLoyalty`, { count: min }), missing: false };
    }
    // Feature 010 (entry-methods.md §11.5).
    case 'confirmEmail':
      return { text: t(`${P}.summaryConfirmEmail`), missing: false };
    case 'emailInvite': {
      const limit = item.referralLimit;
      const count = limit === null || limit === undefined || !Number.isFinite(limit) ? 20 : limit;
      return { text: t(`${P}.summaryInviteLimit`, { count }), missing: false };
    }
    // Feature 011: same text in the collapsed task and in the review.
    case 'instagram':
      return instagramSummaryExtra(item, t);
    default:
      return null;
  }
};

/**
 * Collapsed summary of an Instagram task (docs/design/entry-methods.md §12.7): "{alvo} · {extra}".
 * Without the required datum, the error text ("Perfil não informado"…) with `missing`.
 */
export const instagramSummaryExtra = (item: EntryMethodFormItem, t: TFunction): EntrySummaryExtra | null => {
  if (getEntryActionKind(item.entryType) !== 'instagram') return null;
  const type = item.entryType;
  const errors = validateInstagramFields(item);

  if (type === ENTRY_ACTION_TYPE.INSTAGRAM_PUBLISH_POST) {
    const hashtags = normalizeHashtags(item.entryLabel);
    const mention = instagramHandleLabel(item.targetUrl);
    if (!hashtags && !item.targetUrl.trim()) return { text: t(`${P}.summaryIgPublishMissing`), missing: true };
    if (errors.targetUrl || errors.entryLabel) return { text: t(`${P}.summaryIgInvalidLink`), missing: true };
    return { text: [hashtags, mention].filter(Boolean).join(' · '), missing: false };
  }

  const isPost = INSTAGRAM_POST_TYPES.has(type);
  if (errors.targetUrl) {
    const empty = !item.targetUrl.trim();
    const text = isPost
      ? t(empty ? `${P}.summaryIgPostMissing` : `${P}.summaryIgInvalidLink`)
      : t(empty ? `${P}.summaryIgProfileMissing` : `${P}.summaryIgProfileInvalid`);
    return { text, missing: true };
  }
  const target = isPost ? t(`${P}.summaryIgPost`) : instagramHandleLabel(item.targetUrl) ?? item.targetUrl.trim();
  const keyword = type === ENTRY_ACTION_TYPE.INSTAGRAM_COMMENT ? (item.entryLabel ?? '').trim() : '';
  const extra = type === ENTRY_ACTION_TYPE.INSTAGRAM_TAG_FRIENDS
    ? t(`${P}.summaryIgFriends`, { count: typeof item.minMentions === 'number' ? item.minMentions : 2 })
    : keyword ? `“${keyword}”` : null;
  return { text: [target, extra].filter(Boolean).join(' · '), missing: false };
};

/** "N pontos" of the summary; the referral says "N pontos por indicação", the e-mail invite "por convite". */
export const summaryPointsText = (item: EntryMethodFormItem, t: TFunction): string => {
  const kind = getEntryActionKind(item.entryType);
  if (kind === 'referral') return t(`${P}.summaryPointsPerReferral`, { count: item.entries });
  if (kind === 'emailInvite') return t(`${P}.summaryPointsPerInvite`, { count: item.entries });
  return t(`${P}.summaryPoints`, { count: item.entries });
};
