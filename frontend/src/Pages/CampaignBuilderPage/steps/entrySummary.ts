import type { TFunction } from 'i18next';
import { getEntryActionKind } from '../../../Services/entryActionCatalog';
import { validateSurvey } from '../../../Services/entryMethodValidation';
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
    default:
      return null;
  }
};

/** "N pontos" of the summary; the referral says "N pontos por indicação", the e-mail invite "por convite". */
export const summaryPointsText = (item: EntryMethodFormItem, t: TFunction): string => {
  const kind = getEntryActionKind(item.entryType);
  if (kind === 'referral') return t(`${P}.summaryPointsPerReferral`, { count: item.entries });
  if (kind === 'emailInvite') return t(`${P}.summaryPointsPerInvite`, { count: item.entries });
  return t(`${P}.summaryPoints`, { count: item.entries });
};
