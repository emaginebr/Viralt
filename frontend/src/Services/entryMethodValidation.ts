/**
 * Local validation of the entry actions edited in the campaign builder. Mirrors the backend
 * `CampaignEntryValidator` (contracts/entry-methods-api.md §1 and data-model §3 of feature 008);
 * the API stays the authority.
 */
import type { EntryMethodFormItem, EntrySurvey } from '../types/campaignEntry';
import {
  EMAIL_INVITE_LIMIT_MAX, EMAIL_INVITE_LIMIT_MIN, ENTRY_ACTION_TYPE, INSTAGRAM_POST_TYPES, brandTargetMode,
  entryTypeBrandNetwork, getEntryAction, getEntryActionKind, hasExtraField, isEntryActionAvailable, usesBrandProfile,
} from './entryActionCatalog';
import { brandProfileUrl, isContentUrlFromBrand, type EntryBrandContext } from './brandTarget';
import {
  SURVEY_MAX_OPTIONS, SURVEY_MAX_QUESTIONS, SURVEY_MIN_OPTIONS, SURVEY_OPTION_MAX_LENGTH, SURVEY_QUESTION_MAX_LENGTH,
} from './entrySurvey';
import {
  INSTAGRAM_LABEL_MAX_LENGTH, INSTAGRAM_MIN_MENTIONS_MAX, INSTAGRAM_MIN_MENTIONS_MIN, areValidHashtags,
  instagramPostError, instagramProfileError, normalizeHashtags,
} from './instagram';

export const ENTRY_TITLE_MAX_LENGTH = 300;
export const ENTRY_URL_MAX_LENGTH = 500;
/** Instruction (6) and code hint (8) */
export const ENTRY_INSTRUCTIONS_MAX_LENGTH = 500;
/** Question (7) */
export const ENTRY_QUESTION_MAX_LENGTH = 300;
/** Secret code (8) */
export const ENTRY_CODE_MAX_LENGTH = 100;
/** Wallet network (22) */
export const ENTRY_NETWORK_MAX_LENGTH = 60;
/** Event title (49) */
export const ENTRY_EVENT_TITLE_MAX_LENGTH = 300;
/** Consent text (4) and order number label (16), both in `entryLabel` */
export const ENTRY_CONSENT_MAX_LENGTH = 300;
export const ENTRY_ORDER_LABEL_MAX_LENGTH = 300;
/** Referral limit (3): 1–1000, empty = no limit */
export const REFERRAL_LIMIT_MIN = 1;
export const REFERRAL_LIMIT_MAX = 1000;
/** Loyalty bonus (47): 1–10 previous campaigns */
export const MIN_PREVIOUS_CAMPAIGNS_MIN = 1;
export const MIN_PREVIOUS_CAMPAIGNS_MAX = 10;

export type EntryMethodField =
  | 'entryType'
  | 'title'
  | 'entries'
  | 'targetUrl'
  | 'unlockAfterPoints'
  | 'instructions'
  | 'entryLabel'
  | 'entryValue'
  | 'eventStartAt'
  | 'eventEndAt'
  // Feature 009
  | 'referralLimit'
  | 'minPreviousCampaigns'
  | 'survey'
  // Feature 011: tag friends (55)
  | 'minMentions';

/** i18n key suffix of each error (`campaignBuilder.entries.errors.<code>`). */
export type EntryMethodErrorCode =
  | 'typeUnavailable'
  | 'titleRequired'
  | 'titleTooLong'
  | 'pointsMin'
  | 'urlRequired'
  | 'linkRequired'
  | 'urlInvalid'
  | 'urlTooLong'
  | 'unlockMin'
  | 'instructionsRequired'
  | 'instructionsTooLong'
  | 'questionRequired'
  | 'questionTooLong'
  | 'codeRequired'
  | 'codeTooLong'
  | 'codeSpaces'
  | 'networkTooLong'
  | 'eventTitleTooLong'
  | 'eventEndBeforeStart'
  | 'eventDateRequired'
  // Feature 009 (docs/design/entry-methods.md §10.4)
  | 'consentRequired'
  | 'consentTooLong'
  | 'uploadWhatRequired'
  | 'orderLabelTooLong'
  | 'referralLimitRange'
  // Feature 010: "Convites que pontuam" of the e-mail invite (51)
  | 'inviteLimitRange'
  | 'minPreviousRange'
  | 'surveyEmpty'
  | 'surveyInvalid'
  // Feature 011 (docs/design/entry-methods.md §12.6)
  | 'igProfileRequired'
  | 'igProfileInvalid'
  | 'igProfileIsPost'
  | 'igProfileOtherSite'
  | 'igPostRequired'
  | 'igPostIsProfile'
  | 'igPostOtherSite'
  | 'igPostInvalid'
  | 'igHashtagInvalid'
  | 'igHashtagsTooLong'
  | 'igPublishRequirement'
  | 'igKeywordTooLong'
  | 'igMinMentionsRange'
  // Feature 014 (docs/design/brands.md §9): the brand target of the task
  | 'brandProfileMissing'
  | 'brandSiteMissing'
  | 'urlNotFromBrand';

/** Survey editor errors (i18n `campaignBuilder.entries.errors.<code>`). */
export type SurveyErrorCode =
  | 'questionTextRequired'
  | 'questionTextTooLong'
  | 'optionsMin'
  | 'optionsMax'
  | 'optionRequired'
  | 'optionTooLong'
  | 'optionDuplicate';

export interface SurveyQuestionErrors {
  text?: SurveyErrorCode;
  /** Error of the option list (count) */
  options?: SurveyErrorCode;
  /** Error per option id */
  optionErrors: Record<string, SurveyErrorCode>;
}

export interface SurveyErrors {
  /** No question at all (`surveyEmpty`) or more than 10 */
  survey?: EntryMethodErrorCode;
  /** Per question id (only the questions with some error) */
  questions: Record<string, SurveyQuestionErrors>;
}

export type EntryMethodErrors = Partial<Record<EntryMethodField, EntryMethodErrorCode>>;

/** Campaign data some rules depend on ("Adicionar à agenda" without dates uses the campaign end). */
export interface EntryValidationContext {
  /** Campaign end (`basic.endTime`); empty = no end */
  campaignEndTime?: string | null;
  /**
   * Feature 014: chosen brand and network catalog. Undefined = the brand rules are not checked
   * (brand data unknown); `brand: null` = no brand chosen yet (the review reports it instead).
   */
  brand?: EntryBrandContext;
}

/**
 * Whether the type asks for a `targetUrl` (required for the link actions, optional for type 6; the
 * Instagram profile or post, feature 011).
 */
export const needsTargetUrl = (entryType: number): boolean =>
  getEntryAction(entryType) ? hasExtraField(entryType, 'targetUrl') : entryType === ENTRY_ACTION_TYPE.VISIT_PAGE;

/** Whether the `targetUrl` is required (every level 1 "link" action). */
export const requiresTargetUrl = (entryType: number): boolean => getEntryActionKind(entryType) === 'link';

/** Absolute http/https URL. */
export const isHttpUrl = (value: string): boolean => {
  try {
    const url = new URL(value);
    return (url.protocol === 'http:' || url.protocol === 'https:') && url.hostname.length > 0;
  } catch {
    return false;
  }
};

const urlError = (url: string): EntryMethodErrorCode | null => {
  if (url.length > ENTRY_URL_MAX_LENGTH) return 'urlTooLong';
  if (!isHttpUrl(url)) return 'urlInvalid';
  return null;
};

/** Errors of one item (empty object = valid). */
export const validateEntryMethod = (item: EntryMethodFormItem, context: EntryValidationContext = {}): EntryMethodErrors => {
  const errors: EntryMethodErrors = {};
  if (!isEntryActionAvailable(item.entryType)) errors.entryType = 'typeUnavailable';

  const title = item.title.trim();
  if (!title) errors.title = 'titleRequired';
  else if (title.length > ENTRY_TITLE_MAX_LENGTH) errors.title = 'titleTooLong';

  if (!Number.isInteger(item.entries) || item.entries < 1) errors.entries = 'pointsMin';

  // A mandatory action is always unlocked: the field is disabled and sent as 0.
  if (!item.mandatory && (!Number.isInteger(item.unlockAfterPoints) || item.unlockAfterPoints < 0)) {
    errors.unlockAfterPoints = 'unlockMin';
  }

  const url = item.targetUrl.trim();
  const instructions = (item.instructions ?? '').trim();
  const label = (item.entryLabel ?? '').trim();
  // Feature 014: "Perfil da marca" has no link to type (the API resolves it from the brand).
  const byBrand = usesBrandProfile(item, context.brand?.networks);

  switch (getEntryActionKind(item.entryType)) {
    case 'link': {
      if (byBrand) break;
      // VisitPage keeps its "URL da página" texts; the other link actions ask for "o link".
      if (!url) errors.targetUrl = item.entryType === ENTRY_ACTION_TYPE.VISIT_PAGE ? 'urlRequired' : 'linkRequired';
      else {
        const error = urlError(url);
        if (error) errors.targetUrl = error;
      }
      break;
    }
    case 'custom': {
      if (!instructions) errors.instructions = 'instructionsRequired';
      else if (instructions.length > ENTRY_INSTRUCTIONS_MAX_LENGTH) errors.instructions = 'instructionsTooLong';
      if (url) {
        const error = urlError(url);
        if (error) errors.targetUrl = error;
      }
      break;
    }
    case 'question': {
      if (!label) errors.entryLabel = 'questionRequired';
      else if (label.length > ENTRY_QUESTION_MAX_LENGTH) errors.entryLabel = 'questionTooLong';
      break;
    }
    case 'secretCode': {
      // The code is sent as typed: the API refuses spaces at the ends (SECRET_CODE_SPACES).
      const code = item.entryValue ?? '';
      if (!code.trim()) errors.entryValue = 'codeRequired';
      else if (code.length > ENTRY_CODE_MAX_LENGTH) errors.entryValue = 'codeTooLong';
      else if (code !== code.trim()) errors.entryValue = 'codeSpaces';
      if (instructions.length > ENTRY_INSTRUCTIONS_MAX_LENGTH) errors.instructions = 'instructionsTooLong';
      break;
    }
    case 'wallet': {
      if (label.length > ENTRY_NETWORK_MAX_LENGTH) errors.entryLabel = 'networkTooLong';
      break;
    }
    case 'calendar': {
      if (label.length > ENTRY_EVENT_TITLE_MAX_LENGTH) errors.entryLabel = 'eventTitleTooLong';
      // Both are `datetime-local` values in the same timezone: the text order is the time order.
      const start = (item.eventStartAt ?? '').trim();
      const end = (item.eventEndAt ?? '').trim();
      if (start && end && end < start) errors.eventEndAt = 'eventEndBeforeStart';
      // Without an event end the campaign end is used; with neither the API refuses (EVENT_END_REQUIRED).
      // Only checked when the caller knows the campaign (`campaignEndTime` given, even if empty).
      else if (!end && context.campaignEndTime !== undefined && !(context.campaignEndTime ?? '').trim()) {
        errors.eventEndAt = 'eventDateRequired';
      }
      break;
    }
    case 'referral': {
      const limit = item.referralLimit;
      // Empty (null/undefined) = no limit; NaN (typed but not a number) is an error.
      if (limit !== null && limit !== undefined
        && (!Number.isInteger(limit) || limit < REFERRAL_LIMIT_MIN || limit > REFERRAL_LIMIT_MAX)) {
        errors.referralLimit = 'referralLimitRange';
      }
      break;
    }
    case 'emailInvite': {
      const limit = item.referralLimit;
      // Empty = 20 (the server default); NaN (typed but not a number) is an error.
      if (limit !== null && limit !== undefined
        && (!Number.isInteger(limit) || limit < EMAIL_INVITE_LIMIT_MIN || limit > EMAIL_INVITE_LIMIT_MAX)) {
        errors.referralLimit = 'inviteLimitRange';
      }
      break;
    }
    case 'newsletter': {
      if (!label) errors.entryLabel = 'consentRequired';
      else if (label.length > ENTRY_CONSENT_MAX_LENGTH) errors.entryLabel = 'consentTooLong';
      break;
    }
    case 'upload': {
      if (!instructions) errors.instructions = 'uploadWhatRequired';
      else if (instructions.length > ENTRY_INSTRUCTIONS_MAX_LENGTH) errors.instructions = 'instructionsTooLong';
      break;
    }
    case 'purchase': {
      if (instructions.length > ENTRY_INSTRUCTIONS_MAX_LENGTH) errors.instructions = 'instructionsTooLong';
      if (label.length > ENTRY_ORDER_LABEL_MAX_LENGTH) errors.entryLabel = 'orderLabelTooLong';
      break;
    }
    case 'survey': {
      if (instructions.length > ENTRY_INSTRUCTIONS_MAX_LENGTH) errors.instructions = 'instructionsTooLong';
      const survey = validateSurvey(item.survey);
      if (survey.survey) errors.survey = survey.survey;
      else if (Object.keys(survey.questions).length > 0) errors.survey = 'surveyInvalid';
      break;
    }
    case 'loyalty': {
      const min = item.minPreviousCampaigns;
      if (min === null || min === undefined || !Number.isInteger(min)
        || min < MIN_PREVIOUS_CAMPAIGNS_MIN || min > MIN_PREVIOUS_CAMPAIGNS_MAX) {
        errors.minPreviousCampaigns = 'minPreviousRange';
      }
      break;
    }
    case 'instagram':
      Object.assign(errors, validateInstagramFields(item));
      break;
    default:
      break;
  }

  // Feature 014: the brand target (after the format checks, which win).
  if (!errors.targetUrl) {
    const brandError = brandTargetError(item, context.brand);
    if (brandError) errors.targetUrl = brandError;
  }
  return errors;
};

/**
 * Brand rule of a task (docs/design/brands.md §9.2–§9.4), mirror of the server refusals:
 * "Perfil da marca" without the profile/website → `brandProfileMissing`/`brandSiteMissing`; a
 * network task (or an Instagram post) whose brand has no profile of the network →
 * `brandProfileMissing` (the server asks for it also for content links); a content link outside the
 * brand → `urlNotFromBrand`. Nothing is checked without the brand data.
 */
export const brandTargetError = (
  item: EntryMethodFormItem,
  context: EntryBrandContext | undefined,
): EntryMethodErrorCode | null => {
  const brand = context?.brand;
  if (!context || !brand) return null;
  const { networks } = context;
  const mode = brandTargetMode(item.entryType, networks);
  if (!mode) return null;
  const network = entryTypeBrandNetwork(item.entryType, networks);

  if (usesBrandProfile(item, networks)) {
    if (mode === 'site') return brand.websiteUrl?.trim() ? null : 'brandSiteMissing';
    return brandProfileUrl(brand, network) ? null : 'brandProfileMissing';
  }
  // Legacy Instagram 2/52 saved with a typed profile: kept as is until edited (R10).
  if (mode === 'forcedProfile') return null;
  if ((mode === 'network' || mode === 'instagramPost') && !brandProfileUrl(brand, network)) return 'brandProfileMissing';

  const url = item.targetUrl.trim();
  if (!url || !isHttpUrl(url)) return null;
  return isContentUrlFromBrand(item.entryType, url, brand, networks) ? null : 'urlNotFromBrand';
};

/**
 * Own fields of the Instagram actions (feature 011, data-model §2, mirror of the server rules):
 * profile required in 2/52 and optional in 57; post required in 53–56; keyword (54) up to 100;
 * minimum of friends 1–5 (55); 57 with valid hashtags and/or a profile, at least one of the two.
 * "Diária" is never checked here: it is hidden and sent as false in 2/53/54/55.
 */
export const validateInstagramFields = (item: EntryMethodFormItem): EntryMethodErrors => {
  const errors: EntryMethodErrors = {};
  const type = item.entryType;
  const url = item.targetUrl.trim();
  const label = normalizeHashtags(item.entryLabel);

  if (type === ENTRY_ACTION_TYPE.INSTAGRAM_FOLLOW || type === ENTRY_ACTION_TYPE.INSTAGRAM_VISIT_PROFILE) {
    // Feature 014: with the brand profile there is nothing to type (the brand rule checks it).
    if (usesBrandProfile(item)) return errors;
    const error = instagramProfileError(url);
    if (error) errors.targetUrl = error;
  } else if (INSTAGRAM_POST_TYPES.has(type)) {
    const error = instagramPostError(url);
    if (error) errors.targetUrl = error;
  }

  if (type === ENTRY_ACTION_TYPE.INSTAGRAM_COMMENT && (item.entryLabel ?? '').trim().length > INSTAGRAM_LABEL_MAX_LENGTH) {
    errors.entryLabel = 'igKeywordTooLong';
  }

  if (type === ENTRY_ACTION_TYPE.INSTAGRAM_TAG_FRIENDS) {
    const min = item.minMentions;
    if (typeof min !== 'number' || !Number.isInteger(min) || min < INSTAGRAM_MIN_MENTIONS_MIN || min > INSTAGRAM_MIN_MENTIONS_MAX) {
      errors.minMentions = 'igMinMentionsRange';
    }
  }

  if (type === ENTRY_ACTION_TYPE.INSTAGRAM_PUBLISH_POST) {
    if (url) {
      const error = instagramProfileError(url);
      if (error) errors.targetUrl = error;
    }
    if (label.length > INSTAGRAM_LABEL_MAX_LENGTH) errors.entryLabel = 'igHashtagsTooLong';
    else if (label && !areValidHashtags(label)) errors.entryLabel = 'igHashtagInvalid';
    else if (!label && !url) errors.entryLabel = 'igPublishRequirement';
  }
  return errors;
};

/**
 * Errors of a survey (mirror of the server child validators, R8): 1–10 questions, question text
 * 1–300, choice questions with 2–10 options of 1–100 characters. Repeated option texts (case
 * insensitive) are a UX rule only (§10.4). Questions of kind `text` ignore their hidden options.
 */
export const validateSurvey = (survey: EntrySurvey | null | undefined): SurveyErrors => {
  const result: SurveyErrors = { questions: {} };
  const questions = survey?.questions ?? [];
  if (questions.length === 0) {
    result.survey = 'surveyEmpty';
    return result;
  }
  if (questions.length > SURVEY_MAX_QUESTIONS) result.survey = 'surveyInvalid';

  questions.forEach((question) => {
    const errors: SurveyQuestionErrors = { optionErrors: {} };
    const text = question.text.trim();
    if (!text) errors.text = 'questionTextRequired';
    else if (text.length > SURVEY_QUESTION_MAX_LENGTH) errors.text = 'questionTextTooLong';

    if (question.kind !== 'text') {
      if (question.options.length < SURVEY_MIN_OPTIONS) errors.options = 'optionsMin';
      else if (question.options.length > SURVEY_MAX_OPTIONS) errors.options = 'optionsMax';
      const seen = new Set<string>();
      question.options.forEach((option) => {
        const value = option.text.trim();
        if (!value) {
          errors.optionErrors[option.id] = 'optionRequired';
          return;
        }
        if (value.length > SURVEY_OPTION_MAX_LENGTH) {
          errors.optionErrors[option.id] = 'optionTooLong';
          return;
        }
        const normalized = value.toLocaleLowerCase();
        if (seen.has(normalized)) errors.optionErrors[option.id] = 'optionDuplicate';
        seen.add(normalized);
      });
    }

    if (errors.text || errors.options || Object.keys(errors.optionErrors).length > 0) {
      result.questions[question.id] = errors;
    }
  });
  return result;
};

export const isEntryMethodValid = (item: EntryMethodFormItem, context?: EntryValidationContext): boolean =>
  Object.keys(validateEntryMethod(item, context)).length === 0;

/** True when some item is invalid. */
export const hasEntryMethodErrors = (items: readonly EntryMethodFormItem[], context?: EntryValidationContext): boolean =>
  items.some((item) => !isEntryMethodValid(item, context));

/**
 * Sum of the points of the other items when the unlock threshold can never be reached, otherwise
 * null. A daily item among the others makes any threshold reachable over time (approved rule).
 */
export const unreachableUnlockTotal = (item: EntryMethodFormItem, items: readonly EntryMethodFormItem[]): number | null => {
  if (item.mandatory || !(item.unlockAfterPoints > 0)) return null;
  const others = items.filter((other) => other.key !== item.key);
  if (others.some((other) => other.daily)) return null;
  const total = others.reduce((sum, other) => sum + (Number.isFinite(other.entries) && other.entries > 0 ? other.entries : 0), 0);
  return item.unlockAfterPoints > total ? total : null;
};

/** Points a participant can earn (each daily item counted once), for the informative line. */
export const maxEntryPoints = (items: readonly EntryMethodFormItem[]): number =>
  items.reduce((sum, item) => sum + (Number.isFinite(item.entries) && item.entries > 0 ? item.entries : 0), 0);
