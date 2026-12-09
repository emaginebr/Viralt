import { useEffect, useRef, useState, type MouseEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faArrowRight, faArrowUpRightFromSquare, faAsterisk, faAt, faAward, faCalendarPlus, faCheck, faChevronDown,
  faCircleCheck, faCircleInfo, faClock, faEnvelopeCircleCheck, faFileArrowDown, faFlagCheckered, faHourglassHalf,
  faKey, faLink, faListCheck, faLock, faRotate, faUserPlus, type IconDefinition,
} from '@fortawesome/free-solid-svg-icons';
import { faGoogle } from '@fortawesome/free-brands-svg-icons';
import { Badge, DropdownMenu, Spinner, cn } from '../ui';
import {
  DEFAULT_ENTRY_ACTION_ICON, ENTRY_ACTION_TYPE, entryActionTileStyle, getEntryAction,
} from '../../Services/entryActionCatalog';
import {
  countEmailInvites, countReferrals, emailInviteLimit, isPendingCompletion, isRejectedCompletion, latestCompletionOf,
  type EntryCompletionInput, type EntryMethodStateName,
} from '../../Services/entryMethodState';
import type { MyInviteInfo } from '../../Services/publicService';
import { parseUtcDate } from '../../Services/apiHelpers';
import {
  downloadIcs, formatInstant, googleCalendarUrl, resolveCalendarEvent, type CalendarEvent,
} from '../../Services/calendarLinks';
import type {
  EmailInviteOutcome, EmailSendOutcome, EntryCompletionExtra, EntryCompletionOutcome, EntryMethodData,
  EntrySubmissionInput,
} from '../../types/campaignEntry';
import InstagramBadge from '../InstagramBadge';
import AnswerForm, { type AnswerKind } from './AnswerForm';
import ConfirmEmailCard from './ConfirmEmailCard';
import ConsentForm from './ConsentForm';
import { InstagramAsk, InstagramTrustBody, instagramActionText, instagramTargetHandle } from './InstagramCard';
import InviteFriendsForm, { InviteList } from './InviteFriendsForm';
import ReferralCard, { ReferralCounter } from './ReferralCard';
import SurveyForm from './SurveyForm';
import UploadForm from './UploadForm';
import {
  BUTTON_TONES, buttonBase, compactRowClasses, inlineActionClasses, messageClasses, type CardTone,
} from './cardStyles';

export type { EntryMethodData } from '../../types/campaignEntry';

export type EntryMethodCardMode = 'live' | 'preview';

/** Campaign data used by the "Adicionar à agenda" card (default event and the link in it). */
export interface EntryMethodCardCampaign {
  title: string;
  /** UTC `timestamp without time zone` */
  endTime: string | null;
  timezone: string | null;
  /** Public page of the campaign (goes in the event description) */
  url: string | null;
}

export interface EntryMethodCardProps {
  entry: EntryMethodData;
  /** State computed by `getEntryMethodState` (data-model §6). */
  state: EntryMethodStateName;
  /** Points still missing to unlock (`state === 'locked'`). */
  pointsToUnlock?: number;
  /** Participant registered: false shows the "join first" hint instead of completing. */
  joined: boolean;
  /** `preview`: same look, inert (no window.open, no calls). */
  mode: EntryMethodCardMode;
  /** Credit request running (after the tab was opened). */
  loading?: boolean;
  /** Campaign of the page ("Adicionar à agenda": title, end and timezone). */
  campaign?: EntryMethodCardCampaign;
  /** Answer kept by the server for this task (recap of a done question/code/wallet card). */
  completionValue?: string | null;
  /**
   * Rows of the participant for this task (feature 009): pending/rejected submissions (reason and
   * date of the notes) and the referrals that earned points.
   */
  completions?: readonly EntryCompletionInput[];
  /** Participant's `?ref=` link (referral card). */
  referralLink?: string | null;
  /** Participant e-mail, when the page knows it (newsletter note). */
  participantEmail?: string | null;
  /** Organizer name (loyalty bonus text); without it, "deste organizador". */
  organizerName?: string | null;
  /**
   * Credits the action; called after the target URL was opened in the click itself. The answer
   * actions pass `entryValue` (as typed); newsletter, survey and loyalty pass `extra` (consent,
   * answers). Forms read the outcome to show the inline error.
   */
  onComplete?: (
    entryMethodId: number,
    entryValue?: string | null,
    extra?: EntryCompletionExtra,
  ) => void | Promise<void | EntryCompletionOutcome>;
  /** Upload (5) / purchase (16): sends the file; resolves with the outcome. */
  onSubmitFile?: (entryMethodId: number, submission: EntrySubmissionInput) => void | Promise<void | EntryCompletionOutcome>;
  /** Visitor not registered clicked the action: scroll/focus the registration form. */
  onJoinFirst?: () => void;
  // --- Feature 010: e-mail actions (components.md §34) ---
  /** False when the participant registered without e-mail (cards of 4, 47, 50 go to "Sem e-mail"). */
  participantHasEmail?: boolean;
  /** `myParticipant.emailVerified` (confirm e-mail card); null while unknown */
  emailVerified?: boolean | null;
  /** The campaign requires a confirmed e-mail: the sign-up already sent the link. */
  requireEmailVerification?: boolean;
  /** `myInvites` (e-mail invite card list) */
  invites?: readonly MyInviteInfo[];
  /** `send-confirmation` (confirm e-mail card). */
  onSendConfirmation?: () => Promise<EmailSendOutcome>;
  /** `EMAIL_ALREADY_CONFIRMED`: reload the participant state (no toast). */
  onEmailConfirmedElsewhere?: () => void;
  /** `EMAIL_REQUIRED` came back: the page learns the participant has no e-mail. */
  onEmailRequired?: () => void;
  /** `invite-friends` (e-mail invite card). */
  onInviteFriends?: (entryMethodId: number, emails: string[]) => Promise<EmailInviteOutcome>;
  // --- Feature 012: compact row of the public page (docs/design/campaign-page-layout.md §6.4) ---
  /**
   * `comfortable` (default): the full card (widget, existing uses). `compact`: one row with the
   * link action on it; the rest of the card is a disclosure panel, always mounted (typed text stays).
   */
  density?: EntryMethodCardDensity;
  /** `compact`: panel open (controlled by the task list). Uncontrolled when omitted. */
  expanded?: boolean;
  /** `compact`: the row's disclosure button was activated. */
  onToggle?: () => void;
  /** `compact`: an error came back for this task (the list opens it to show the message). */
  onRequestOpen?: () => void;
}

export type EntryMethodCardDensity = 'compact' | 'comfortable';

/** Kinds completed by the row's own link action (the organizer link opens in a new tab). */
const isLinkKind = (kind: string | null): boolean => kind === 'link' || kind === null;

/** Organizer instruction shown under the title of a link task (not a copy of the title). */
const hasLinkDescription = (entry: EntryMethodData): boolean =>
  !!entry.description && entry.description !== entry.title;

/**
 * Compact row with a disclosure panel (§6.4 "Expansível"): every kind with a body (forms,
 * instructions, referral, Instagram steps…) and a link task with a description. Only for a
 * registered participant: a visitor's rows have no action and no panel.
 */
export const isCompactExpandable = (entry: EntryMethodData, joined: boolean): boolean => {
  if (!joined) return false;
  const kind = getEntryAction(entry.entryType)?.kind ?? null;
  return isLinkKind(kind) ? hasLinkDescription(entry) : true;
};

interface StateView {
  tone: CardTone;
  icon: IconDefinition;
  /** Icon before (left) or after (right) the label. */
  iconSide: 'left' | 'right' | 'none';
  labelKey: string | null;
  support: { icon: IconDefinition; text: string; className: string; box?: string; iconClassName?: string } | null;
}

/**
 * CTAs that do not name the platform: the accessible name adds it in parentheses
 * (docs/design/entry-methods.md §9.3, item 3).
 */
const CTA_WITHOUT_PLATFORM: ReadonlySet<string> = new Set([
  'youtube', 'reddit', 'etsy', 'ebay', 'eventbrite', 'rss', 'podcast', 'crowdfunding', 'blogComment',
  'downloadApp', 'leaveReview',
]);

const ANSWER_KINDS: ReadonlySet<string> = new Set<AnswerKind>(['question', 'secretCode', 'wallet']);

/** Level 3 kinds with a form in the card (feature 009, components.md §31). */
const LEVEL3_FORM_KINDS: ReadonlySet<string> = new Set(['upload', 'purchase', 'survey', 'newsletter']);

/** Kinds whose preview shows the body "as if registered" (§27.8 and §31.8). */
const PREVIEW_BODY_KINDS: ReadonlySet<string> = new Set([
  'question', 'secretCode', 'wallet', 'calendar', 'referral', 'newsletter', 'upload', 'purchase', 'survey', 'loyalty',
  'confirmEmail', 'emailInvite', 'instagram',
]);

/** Kinds that need the participant's e-mail: without it the card shows "Sem e-mail" (§31.5, §34.2). */
const EMAIL_KINDS: ReadonlySet<string> = new Set(['newsletter', 'loyalty', 'confirmEmail']);

/** Host of a link without `www.` ("Abre {host} em nova aba"). */
const hostOf = (url: string | null): string | null => {
  if (!url) return null;
  try {
    return new URL(url).hostname.replace(/^www\./, '');
  } catch {
    return null;
  }
};

/** Participant's entry action card (docs/design/entry-methods.md §3 and §9.3, components.md §27 and §31). */
const EntryMethodCard = ({
  entry, state, pointsToUnlock = 0, joined, mode, loading = false, campaign, completionValue = null,
  completions = [], referralLink = null, participantEmail = null, organizerName = null,
  onComplete, onSubmitFile, onJoinFirst,
  participantHasEmail = true, emailVerified = null, requireEmailVerification = false, invites = [],
  onSendConfirmation, onEmailConfirmedElsewhere, onEmailRequired, onInviteFriends,
  density = 'comfortable', expanded, onToggle, onRequestOpen,
}: EntryMethodCardProps) => {
  const { t, i18n } = useTranslation();
  const action = getEntryAction(entry.entryType);
  const kind = action?.kind ?? null;
  const icon = action?.icon ?? DEFAULT_ENTRY_ACTION_ICON;
  const actionLabel = action ? t(`entryActions.${action.key}.name`) : t('entryMethod.state.defaultAction');
  // Feature 011: Instagram task ("Abrir no Instagram", then "Já fiz" → complete-entry).
  const isInstagram = kind === 'instagram';
  // The button says what it does ("Visitar página", "Seguir @marca"); unknown/unavailable types keep the name.
  const ctaLabel = isInstagram ? instagramActionText(t, entry) : action?.ctaKey ? t(action.ctaKey) : actionLabel;
  const askId = `em-${entry.entryMethodId}-ask`;
  const titleId = `em-${entry.entryMethodId}-title`;
  const statusId = `em-${entry.entryMethodId}-status`;
  const lockedNoteId = `em-${entry.entryMethodId}-locked-note`;
  const loyaltyMsgId = `em-${entry.entryMethodId}-msg`;
  const loyaltyIntroId = `em-${entry.entryMethodId}-intro`;
  const isPreview = mode === 'preview';
  const isReferral = kind === 'referral';
  const isModerated = kind === 'upload' || kind === 'purchase';
  const compact = density === 'compact';
  const bodyId = `em-${entry.entryMethodId}-body`;
  const toggleId = `em-${entry.entryMethodId}-toggle`;
  const actionId = `em-${entry.entryMethodId}-action`;

  /** Compact panel state when the parent does not control it. */
  const [ownExpanded, setOwnExpanded] = useState(false);
  const isExpanded = expanded ?? ownExpanded;
  const toggleExpanded = (): void => {
    if (onToggle) onToggle();
    else setOwnExpanded((open) => !open);
  };
  /** A refusal came back: a compact row opens so its inline message is seen (FR-010). */
  const requestOpen = (): void => {
    if (!compact) return;
    if (onRequestOpen) onRequestOpen();
    else setOwnExpanded(true);
  };

  /** EMAIL_REQUIRED came back (newsletter, loyalty): the card turns into the "no e-mail" state. */
  const [noEmail, setNoEmail] = useState(false);
  /** LOYALTY_NOT_ELIGIBLE: the button stays blocked until the page is reloaded (§31.6). */
  const [loyaltyRefused, setLoyaltyRefused] = useState(false);
  const [loyaltyChecking, setLoyaltyChecking] = useState(false);
  const [loyaltyMessage, setLoyaltyMessage] = useState<string | null>(null);

  const isEmailInvite = kind === 'emailInvite';
  const isDone = state === 'done' || state === 'doneToday' || state === 'referralCapped' || state === 'inviteCapped';
  // A rejected submission is available again (with the reason above the form).
  const isAvailable = state === 'available' || state === 'rejected';
  const needsJoin = isAvailable && !joined;
  const isMandatoryStart = state === 'available' && joined && entry.mandatory;
  const answerKind = kind && ANSWER_KINDS.has(kind) ? (kind as AnswerKind) : null;
  const level3FormKind = kind && LEVEL3_FORM_KINDS.has(kind) ? kind : null;
  const hasForm = answerKind !== null || level3FormKind !== null;
  // The preview shows the body "as if registered" (components.md §27.8 and §31.8).
  const previewAsJoined = isPreview && kind !== null && PREVIEW_BODY_KINDS.has(kind);
  const blockedByEmail = isAvailable && !isPreview && (noEmail || !participantHasEmail) && kind !== null && EMAIL_KINDS.has(kind);
  // The form keeps its own "Enviando…" state (and its messages) while the page credits it.
  const showsBody = isAvailable && (joined || previewAsJoined)
    && (!loading || hasForm || kind === 'confirmEmail' || isInstagram) && !blockedByEmail;
  const showsForm = showsBody && hasForm;
  // Instagram (§37.3): the two steps ("Abrir no Instagram", "Já fiz").
  const showsInstagram = showsBody && isInstagram;
  const showsCalendar = showsBody && kind === 'calendar';
  const showsReferral = isReferral && ((state === 'available' && (joined || isPreview)) || state === 'referralCapped');
  const showsLoyalty = showsBody && kind === 'loyalty';
  const showsConfirmEmail = showsBody && kind === 'confirmEmail';
  const showsInvite = isEmailInvite && ((state === 'available' && (joined || isPreview)) || state === 'inviteCapped');
  const opensTab = isAvailable && joined && !!entry.url && kind !== 'calendar';
  const host = kind === 'custom' ? hostOf(entry.url) : null;

  const ownRows = completions.filter((row) => row.entryMethodId === entry.entryMethodId);
  const referralCount = isReferral ? countReferrals(entry.entryMethodId, ownRows) : 0;
  const inviteCount = isEmailInvite ? countEmailInvites(entry.entryMethodId, ownRows) : 0;
  const inviteLimit = emailInviteLimit(entry.referralLimit);
  const referralLimit = entry.referralLimit ?? null;
  const latestRow = latestCompletionOf(entry.entryMethodId, ownRows);
  const rejection = state === 'rejected' && latestRow && isRejectedCompletion(latestRow)
    ? { reason: latestRow.rejectionReason ?? null }
    : null;

  const buttonRef = useRef<HTMLButtonElement>(null);
  /** Focus goes to the "Concluída"/"Em análise" button once the card changes after a form/menu choice. */
  const focusDoneRef = useRef(false);

  // "+N pontos" pops when the card turns done (not when it is first rendered done, nor "em análise").
  const previousState = useRef(state);
  const [popped, setPopped] = useState(false);
  useEffect(() => {
    const prev = previousState.current;
    const wasDone = prev === 'done' || prev === 'doneToday' || prev === 'referralCapped' || prev === 'inviteCapped';
    if (isDone && !wasDone && state !== 'referralCapped' && state !== 'inviteCapped') setPopped(true);
    if ((isDone || state === 'pending') && focusDoneRef.current) {
      focusDoneRef.current = false;
      buttonRef.current?.focus();
    }
    previousState.current = state;
  }, [state, isDone]);

  const timezone = campaign?.timezone ?? null;

  /** "Recebemos seu arquivo em 6/12 às 15:02…" (campaign timezone), §31.3. */
  const pendingNote = (): string => {
    const pendingRow = ownRows.filter(isPendingCompletion).pop() ?? null;
    const instant = parseUtcDate(pendingRow?.completedAt ?? null);
    if (Number.isNaN(instant)) {
      return t('entryMethod.upload.pendingNoteNoDate', { count: entry.points });
    }
    const when = {
      count: entry.points,
      date: formatInstant(instant, timezone, i18n.language, { day: 'numeric', month: 'numeric' }),
      time: formatInstant(instant, timezone, i18n.language, { hour: '2-digit', minute: '2-digit' }),
    };
    return t('entryMethod.upload.pendingNote', when);
  };

  /** "Volte amanhã para…" of the daily Instagram tasks (52, 56, 57), §37.5. */
  const instagramComeBack = (): string | null => {
    if (!isInstagram) return null;
    if (entry.entryType === ENTRY_ACTION_TYPE.INSTAGRAM_VISIT_PROFILE) {
      return t('instagram.daily.comeBack.visit', { handle: instagramTargetHandle(entry) ?? t('instagram.profilePlaceholder') });
    }
    if (entry.entryType === ENTRY_ACTION_TYPE.INSTAGRAM_SHARE) return t('instagram.daily.comeBack.share');
    if (entry.entryType === ENTRY_ACTION_TYPE.INSTAGRAM_PUBLISH_POST) return t('instagram.daily.comeBack.publish');
    return null;
  };

  const view = ((): StateView => {
    if (blockedByEmail) {
      return {
        tone: 'blocked', icon: faAt, iconSide: 'left', labelKey: null,
        support: { icon: faAt, text: t('entryMethod.errors.EMAIL_REQUIRED'), className: 'font-semibold text-foreground' },
      };
    }
    switch (state) {
      case 'done':
        return { tone: 'done', icon: faCircleCheck, iconSide: 'left', labelKey: 'entryMethod.state.done', support: null };
      case 'doneToday': {
        const comeBack = instagramComeBack();
        return {
          tone: 'done', icon: faCircleCheck, iconSide: 'left', labelKey: 'entryMethod.state.doneToday',
          support: comeBack
            ? { icon: faClock, text: comeBack, className: 'text-foreground', iconClassName: 'text-muted-foreground' }
            : { icon: faClock, text: t('entryMethod.state.doneTodayHint'), className: 'text-muted-foreground' },
        };
      }
      case 'referralCapped':
        return { tone: 'done', icon: faFlagCheckered, iconSide: 'left', labelKey: 'entryMethod.referral.capped', support: null };
      case 'inviteCapped':
        return { tone: 'done', icon: faFlagCheckered, iconSide: 'left', labelKey: 'entryMethod.emailInvite.capped', support: null };
      case 'waitingEmail':
        // Feature 010 (§34.4): the campaign counts points only after the e-mail is confirmed.
        return {
          tone: 'blocked', icon: faEnvelopeCircleCheck, iconSide: 'left', labelKey: null,
          support: {
            icon: participantHasEmail ? faEnvelopeCircleCheck : faAt,
            text: participantHasEmail ? t('entryMethod.state.waitingEmail') : t('entryMethod.errors.EMAIL_REQUIRED'),
            className: 'font-semibold text-foreground',
          },
        };
      case 'pending':
        return {
          tone: 'blocked', icon: faHourglassHalf, iconSide: 'left', labelKey: 'entryMethod.state.pending',
          support: {
            icon: faHourglassHalf,
            text: pendingNote(),
            className: 'text-foreground',
            box: 'rounded-md bg-warning-subtle px-3 py-2.5',
            iconClassName: 'text-warning',
          },
        };
      case 'locked':
        return {
          tone: 'blocked', icon: faLock, iconSide: 'left', labelKey: null,
          support: { icon: faLock, text: t('entryMethod.state.locked', { count: pointsToUnlock }), className: 'font-semibold text-foreground' },
        };
      case 'waitingMandatory':
        return {
          tone: 'blocked', icon: faLock, iconSide: 'left', labelKey: null,
          support: { icon: faListCheck, text: t('entryMethod.state.waitingMandatory'), className: 'text-muted-foreground' },
        };
      case 'closed':
        return {
          tone: 'blocked', icon: faFlagCheckered, iconSide: 'left', labelKey: null,
          support: { icon: faFlagCheckered, text: t('entryMethod.state.closed'), className: 'text-muted-foreground' },
        };
      default:
        if (needsJoin && !previewAsJoined) {
          return {
            // Same look as available, without the new-tab icon (the click does not open the URL).
            tone: 'active', icon: faUserPlus, iconSide: 'none', labelKey: null,
            support: { icon: faUserPlus, text: t('entryMethod.joinFirst'), className: 'text-muted-foreground' },
          };
        }
        if (kind === 'custom') {
          return {
            tone: 'active', icon: faCheck, iconSide: 'left', labelKey: null,
            support: host
              ? { icon: faLink, text: t('entryMethod.custom.opensHost', { host }), className: 'text-muted-foreground' }
              : null,
          };
        }
        return {
          tone: 'active', icon: faArrowUpRightFromSquare, iconSide: 'right', labelKey: null,
          support: isMandatoryStart
            ? { icon: faArrowRight, text: t('entryMethod.state.startHere'), className: 'font-semibold text-foreground' }
            : null,
        };
    }
  })();

  const interactive = mode === 'live' && isAvailable && !loading && !blockedByEmail;
  const label = loading ? t('entryMethod.state.registering') : view.labelKey ? t(view.labelKey) : ctaLabel;
  const platformSuffix = kind === 'link' && action && CTA_WITHOUT_PLATFORM.has(action.key) ? ` (${actionLabel})` : '';

  const handleClick = (event: MouseEvent<HTMLButtonElement>) => {
    if (!interactive) {
      event.preventDefault();
      return;
    }
    if (!joined) {
      onJoinFirst?.();
      return;
    }
    // The level 3, e-mail and Instagram actions complete through their own body (referral never calls the endpoint).
    if (kind === 'referral' || level3FormKind !== null || kind === 'loyalty' || kind === 'confirmEmail' || isEmailInvite
      || isInstagram) return;
    // Opened synchronously in the click gesture (before any await), or it is blocked as a pop-up.
    if (entry.url) window.open(entry.url, '_blank', 'noopener');
    void onComplete?.(entry.entryMethodId);
  };

  /**
   * Form submit: the focus goes to "Concluída"/"Em análise" when the card changes, so the flag is
   * set before the request (the card may re-render before the promise resolves) and cleared on refusal.
   */
  const withDoneFocus = async (
    send: () => void | Promise<void | EntryCompletionOutcome>,
  ): Promise<void | EntryCompletionOutcome> => {
    focusDoneRef.current = true;
    try {
      const outcome = (await send()) as EntryCompletionOutcome | undefined;
      if (outcome && !outcome.ok) {
        focusDoneRef.current = false;
        requestOpen();
      }
      return outcome;
    } catch (error) {
      focusDoneRef.current = false;
      requestOpen();
      throw error;
    }
  };

  const submitAnswer = (value: string) => withDoneFocus(() => onComplete?.(entry.entryMethodId, value));

  const handleEmailRequired = () => {
    focusDoneRef.current = false;
    setNoEmail(true);
  };

  // --- "Resgatar bônus" (type 47) ---
  const claimLoyalty = async () => {
    if (!interactive || loyaltyChecking || loyaltyRefused) return;
    setLoyaltyMessage(null);
    setLoyaltyChecking(true);
    let outcome: EntryCompletionOutcome | undefined;
    try {
      outcome = (await withDoneFocus(() => onComplete?.(entry.entryMethodId, null, {}))) as EntryCompletionOutcome | undefined;
    } catch {
      outcome = { ok: false, network: true };
    }
    setLoyaltyChecking(false);
    if (!outcome || outcome.ok) return;
    if (outcome.code === 'LOYALTY_NOT_ELIGIBLE') {
      setLoyaltyRefused(true);
      setLoyaltyMessage(t('entryMethod.errors.LOYALTY_NOT_ELIGIBLE'));
    } else if (outcome.code === 'EMAIL_REQUIRED') {
      handleEmailRequired();
    } else if (outcome.rateLimited) {
      setLoyaltyMessage(t('entryMethod.errors.rateLimited'));
    } else if (outcome.network) {
      setLoyaltyMessage(t('entryMethod.errors.network'));
    }
  };

  // --- "Adicionar à agenda" (type 49) ---
  const calendarEvent = kind === 'calendar'
    ? resolveCalendarEvent(entry, { title: campaign?.title ?? entry.title, endTime: campaign?.endTime ?? null })
    : null;

  const toCalendarEvent = (): CalendarEvent | null => (calendarEvent ? {
    title: calendarEvent.title,
    start: calendarEvent.start,
    end: calendarEvent.end,
    description: entry.instructions ?? null,
    url: campaign?.url ?? null,
    uid: `campaign-entry-${entry.entryMethodId}`,
  } : null);

  const chooseCalendar = (option: 'ics' | 'google') => {
    if (!interactive) return;
    const event = toCalendarEvent();
    if (event) {
      if (option === 'google') {
        // In the gesture itself, before any await (pop-up blockers).
        window.open(googleCalendarUrl(event), '_blank', 'noopener');
      } else {
        try {
          downloadIcs(event);
        } catch {
          /* the download is best effort; the points are still credited (honor system) */
        }
      }
    }
    focusDoneRef.current = true;
    void onComplete?.(entry.entryMethodId);
  };

  const unlockAt = Math.max(0, entry.unlockAfterPoints || 0);
  const progress = state === 'locked' && unlockAt > 0
    ? Math.min(100, Math.max(0, ((unlockAt - pointsToUnlock) / unlockAt) * 100))
    : 0;

  const buttonIcon = loading
    ? <Spinner size="sm" decorative />
    : <FontAwesomeIcon icon={view.icon} aria-hidden="true" />;

  const tileStyle = !isDone && action?.available ? entryActionTileStyle(action) : undefined;
  // Text shown under the title: the organizer's instruction of a link task (the other kinds show
  // their own fields in the body).
  const showDescription = (kind === 'link' || kind === null)
    && !!entry.description && entry.description !== entry.title;

  const recap = (() => {
    if (!isDone) return null;
    // Level 3 recaps (components.md §31): approval, survey thanks, newsletter subscribed.
    if (kind === 'upload' || kind === 'purchase') {
      return (
        <p className="flex items-center gap-2 text-sm text-foreground">
          <FontAwesomeIcon icon={faCircleCheck} className="text-success" aria-hidden="true" />
          {t(kind === 'purchase' ? 'entryMethod.purchase.approved' : 'entryMethod.upload.approved')}
        </p>
      );
    }
    if (isInstagram) return null;
    if (kind === 'survey') return <p className="text-sm text-foreground">{t('entryMethod.survey.done')}</p>;
    if (kind === 'confirmEmail') return <p className="text-sm text-foreground">{t('entryMethod.confirmEmail.done')}</p>;
    if (kind === 'newsletter') return <p className="text-sm text-foreground">{t('entryMethod.newsletter.done')}</p>;
    if (!answerKind || !completionValue) return null;
    if (answerKind === 'question') {
      return (
        <p className="break-words text-sm text-foreground">
          <span className="font-semibold">{t('entryMethod.answer.sentAnswerLabel')}</span> {completionValue}
        </p>
      );
    }
    if (answerKind === 'secretCode') {
      return (
        <p className="flex items-center gap-2 text-sm text-foreground">
          <FontAwesomeIcon icon={faKey} className="text-success" aria-hidden="true" />
          {t('entryMethod.answer.codeAccepted')}
        </p>
      );
    }
    return (
      <p className="text-sm text-foreground">
        <span className="font-semibold">{t('entryMethod.answer.walletSavedLabel')}</span>{' '}
        <span className="break-all font-mono">{completionValue}</span>
      </p>
    );
  })();

  const eventBlock = calendarEvent && (
    <div className="flex items-center gap-3 rounded-md bg-surface-2 p-3">
      <span aria-hidden="true" className="flex w-12 shrink-0 flex-col items-center rounded-md bg-surface py-1 shadow-sm">
        <span className="text-xs font-semibold uppercase text-muted-foreground">
          {formatInstant(calendarEvent.start, timezone, i18n.language, { month: 'short' }).replace('.', '')}
        </span>
        <span className="font-display text-xl font-bold leading-none tabular-nums text-foreground">
          {formatInstant(calendarEvent.start, timezone, i18n.language, { day: 'numeric' })}
        </span>
      </span>
      <div className="min-w-0">
        <p className="break-words font-semibold text-foreground">{calendarEvent.title}</p>
        <p className="text-sm text-muted-foreground">
          <time dateTime={calendarEvent.start.toISOString()}>
            {formatInstant(calendarEvent.start, timezone, i18n.language, {
              weekday: 'short', day: 'numeric', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit',
            })}
          </time>
          {calendarEvent.hasEnd && (
            <>
              {'–'}
              <time dateTime={calendarEvent.end.toISOString()}>
                {formatInstant(calendarEvent.end, timezone, i18n.language, { hour: '2-digit', minute: '2-digit' })}
              </time>
            </>
          )}
        </p>
      </div>
    </div>
  );

  const calendarTrigger = (
    <button
      type="button"
      aria-haspopup="menu"
      className={cn(buttonBase, BUTTON_TONES.active)}
    >
      <FontAwesomeIcon icon={faCalendarPlus} aria-hidden="true" />
      <span>
        {ctaLabel}
        <span className="sr-only">
          {': '}
          {t('entryMethod.state.actionDetails', { title: entry.title, count: entry.points })}
        </span>
      </span>
      <FontAwesomeIcon icon={faChevronDown} className="text-sm" aria-hidden="true" />
    </button>
  );

  const calendarItem = (title: string, hint: string) => (
    <span className="flex min-h-12 flex-col justify-center py-1">
      <span className="font-semibold">{title}</span>
      <span className="text-xs text-muted-foreground">{hint}</span>
    </span>
  );

  /** Organizer text shown above the button while the form is not offered (custom, upload, purchase, survey). */
  const howToBlock = (() => {
    if (isDone || showsForm) return null;
    const text = entry.instructions?.trim();
    if (!text) return null;
    if (kind === 'survey') return <p className="whitespace-pre-line break-words text-sm text-foreground">{text}</p>;
    const titleKey = kind === 'custom'
      ? 'entryMethod.custom.howTo'
      : kind === 'upload'
        ? 'entryMethod.upload.howTo'
        : kind === 'purchase'
          ? 'entryMethod.purchase.howTo'
          : null;
    if (!titleKey || (isModerated && state === 'pending')) return null;
    return (
      <div className="flex flex-col gap-1 rounded-md bg-surface-2 px-3 py-2.5">
        <p className="text-xs font-semibold uppercase tracking-wide text-muted-foreground">{t(titleKey)}</p>
        <p className="whitespace-pre-line break-words text-sm text-foreground">{text}</p>
      </div>
    );
  })();

  /** Referral link in the preview: an example, never a real code (§31.8). */
  const previewReferralLink = `${campaign?.url || 'https://…/c/…'}?ref=…`;
  const shareLink = isPreview ? previewReferralLink : referralLink;

  const form = (() => {
    if (!showsForm) return null;
    if (answerKind) {
      return <AnswerForm kind={answerKind} entry={entry} preview={isPreview} onSubmit={submitAnswer} />;
    }
    if (kind === 'upload' || kind === 'purchase') {
      return (
        <UploadForm
          kind={kind}
          entry={entry}
          preview={isPreview}
          rejection={rejection}
          onSubmit={(submission) => withDoneFocus(() => onSubmitFile?.(entry.entryMethodId, submission))}
        />
      );
    }
    if (kind === 'survey') {
      return (
        <SurveyForm
          entry={entry}
          preview={isPreview}
          onSubmit={(surveyAnswers) => withDoneFocus(() => onComplete?.(entry.entryMethodId, null, { surveyAnswers }))}
        />
      );
    }
    if (kind === 'newsletter') {
      return (
        <ConsentForm
          entry={entry}
          email={participantEmail}
          preview={isPreview}
          onSubmit={() => withDoneFocus(() => onComplete?.(entry.entryMethodId, null, { consent: true }))}
          onEmailRequired={handleEmailRequired}
        />
      );
    }
    return null;
  })();

  const loyaltyIntro = organizerName?.trim()
    ? t('entryMethod.loyalty.intro', { organizer: organizerName.trim() })
    : t('entryMethod.loyalty.introNoName');

  const loyaltyBody = showsLoyalty && (
    <>
      <p id={loyaltyIntroId} className="text-sm text-foreground">{loyaltyIntro}</p>
      <button
        ref={buttonRef}
        type="button"
        aria-disabled={(mode === 'live' && (loyaltyRefused || loyaltyChecking)) || undefined}
        aria-busy={loyaltyChecking || undefined}
        aria-describedby={`${loyaltyIntroId} ${loyaltyMsgId}`}
        onClick={() => { void claimLoyalty(); }}
        className={cn(buttonBase, BUTTON_TONES[loyaltyRefused ? 'blocked' : 'active'], loyaltyChecking && 'cursor-progress')}
      >
        {loyaltyChecking ? <Spinner size="sm" decorative /> : <FontAwesomeIcon icon={loyaltyRefused ? faLock : faAward} aria-hidden="true" />}
        <span>
          {loyaltyChecking ? t('entryMethod.loyalty.checking') : ctaLabel}
          {!loyaltyChecking && (
            <span className="sr-only">
              {': '}
              {t('entryMethod.state.actionDetails', { title: entry.title, count: entry.points })}
            </span>
          )}
        </span>
      </button>
      {/* `polite`: a refusal here is not the participant's mistake (§31.6). */}
      <p id={loyaltyMsgId} aria-live="polite" aria-atomic="true" className={messageClasses('info')}>
        {loyaltyMessage && (
          <>
            <FontAwesomeIcon icon={faCircleInfo} className="mt-0.5 text-muted-foreground" aria-hidden="true" />
            <span>{loyaltyMessage}</span>
          </>
        )}
      </p>
    </>
  );

  // --- "Confirmar e-mail" (type 50) and "Convidar amigos por e-mail" (type 51), feature 010 ---
  const confirmEmailBody = showsConfirmEmail && (
    <ConfirmEmailCard
      entry={entry}
      preview={isPreview}
      email={participantEmail}
      emailVerified={emailVerified}
      sentOnSignup={requireEmailVerification}
      onSend={onSendConfirmation}
      onClaim={() => withDoneFocus(() => onComplete?.(entry.entryMethodId, null, {}))}
      onEmailRequired={() => {
        handleEmailRequired();
        onEmailRequired?.();
      }}
      onAlreadyConfirmed={onEmailConfirmedElsewhere}
    />
  );

  // Each invite sent is worth the points of the task.
  const invitePoints = inviteCount * entry.points;

  const inviteBody = showsInvite && (
    <InviteFriendsForm
      entry={entry}
      preview={isPreview}
      sentCount={isPreview ? 0 : inviteCount}
      limit={inviteLimit}
      capped={state === 'inviteCapped'}
      pointsEarned={invitePoints}
      invites={isPreview ? [] : invites}
      ownEmail={participantEmail}
      timezone={timezone}
      onInvite={onInviteFriends
        ? async (emails: string[]): Promise<EmailInviteOutcome> => {
          const outcome = await onInviteFriends(entry.entryMethodId, emails);
          if (!outcome.ok) requestOpen();
          return outcome;
        }
        : undefined}
    />
  );

  const referralLocked = isReferral && (state === 'locked' || state === 'waitingMandatory');
  // Instagram: the "O que fazer" block stays visible in every state but done (§37.5).
  const showsInstagramAsk = isInstagram && !isDone;
  const mainDescribedBy = [
    showsInstagramAsk ? askId : null, view.support ? statusId : null, referralLocked ? lockedNoteId : null,
  ].filter(Boolean).join(' ') || undefined;

  const showsMainButton = !showsForm && !showsCalendar && !showsReferral && !showsLoyalty && !showsConfirmEmail && !showsInvite
    && !showsInstagram;

  // --- Instagram (feature 011, components.md §37) ---
  // Every Instagram action (2, 52–57): "Abrir no Instagram", then "Já fiz" (complete-entry).
  const instagramBody = showsInstagram && (
    <InstagramTrustBody
      entry={entry}
      askId={askId}
      preview={isPreview}
      loading={loading}
      doneRef={buttonRef}
      onDone={() => { void withDoneFocus(() => onComplete?.(entry.entryMethodId)); }}
    />
  );

  const pointsText = isReferral
    ? t('entryMethod.referral.pointsBadge', { count: entry.points })
    : isEmailInvite
      ? t('entryMethod.emailInvite.pointsBadge', { count: entry.points })
      : t('entryMethod.points', { count: entry.points });

  const tile = (sizeClasses: string) => (
    <span
      aria-hidden="true"
      className={cn(
        'relative grid shrink-0 place-items-center rounded-md',
        sizeClasses,
        isDone ? 'bg-surface text-success' : tileStyle ? 'ring-1 ring-inset ring-foreground/10' : 'bg-surface-2 text-accent',
      )}
      style={tileStyle}
    >
      <FontAwesomeIcon icon={isDone ? faCircleCheck : icon} />
      {/* Instagram (§37.1): tile in the campaign primary + the faInstagram badge, never the brand color. */}
      {isInstagram && !isDone && <InstagramBadge />}
    </span>
  );

  const mandatoryBadge = (
    // Solid fill: the organizer color is never used as text (tokens.md §8.3).
    <Badge variant="primarySolid" icon={<FontAwesomeIcon icon={faAsterisk} />}>
      {t('entryMethod.state.mandatory')}
    </Badge>
  );
  const dailyBadge = (
    <Badge variant="info" icon={<FontAwesomeIcon icon={faRotate} />}>{t('entryMethod.state.daily')}</Badge>
  );

  /** Everything below the header: forms, steps, recaps, main button and its messages. */
  const bodyContent = (
    <>
      {howToBlock}

      {showsInstagramAsk && <InstagramAsk entry={entry} id={askId} preview={isPreview} />}
      {instagramBody}

      {form}

      {showsCalendar && (
        <>
          {eventBlock}
          {isPreview ? calendarTrigger : (
            <DropdownMenu
              // Non-modal: the public page around keeps no aria-hidden on focusable links (axe aria-hidden-focus).
              modal={false}
              align="start"
              className="w-(--radix-dropdown-menu-trigger-width)"
              trigger={calendarTrigger}
              items={[
                {
                  icon: <FontAwesomeIcon icon={faFileArrowDown} className="size-5 text-muted-foreground" />,
                  label: calendarItem(t('entryMethod.calendar.ics'), t('entryMethod.calendar.icsHint')),
                  onSelect: () => chooseCalendar('ics'),
                },
                {
                  icon: <FontAwesomeIcon icon={faGoogle} className="size-5 text-muted-foreground" />,
                  label: calendarItem(t('entryMethod.calendar.google'), t('entryMethod.calendar.googleHint')),
                  onSelect: () => chooseCalendar('google'),
                },
              ]}
            />
          )}
        </>
      )}

      {showsReferral && shareLink && (
        <ReferralCard
          id={entry.entryMethodId}
          points={entry.points}
          referralLink={shareLink}
          count={referralCount}
          limit={referralLimit}
          capped={state === 'referralCapped'}
          preview={isPreview}
          campaignTitle={campaign?.title ?? entry.title}
          shareText={t('public.share_message', { link: shareLink })}
        />
      )}

      {loyaltyBody}

      {confirmEmailBody}

      {inviteBody}

      {(showsMainButton || (showsReferral && !shareLink)) && (
        <button
          ref={buttonRef}
          type="button"
          // Preview: inert through its container (`inert`), so it keeps the live look.
          aria-disabled={mode === 'live' && !interactive ? true : undefined}
          aria-busy={loading || undefined}
          aria-describedby={mainDescribedBy}
          onClick={handleClick}
          className={cn(buttonBase, BUTTON_TONES[view.tone], loading && 'cursor-progress')}
        >
          {(view.iconSide === 'left' || loading) && buttonIcon}
          <span>
            {label}
            {isAvailable && !loading && (
              <span className="sr-only">
                {platformSuffix}
                {': '}
                {t('entryMethod.state.actionDetails', { title: entry.title, count: entry.points })}
                {opensTab && ` ${t('shared.opensNewTab')}`}
              </span>
            )}
          </span>
          {view.iconSide === 'right' && !loading && buttonIcon}
          {kind === 'custom' && isAvailable && joined && !loading && entry.url && (
            <FontAwesomeIcon icon={faArrowUpRightFromSquare} aria-hidden="true" />
          )}
        </button>
      )}

      {recap}

      {view.support && (showsMainButton || isMandatoryStart) && (
        <div id={statusId} className="flex flex-col gap-1">
          <p className={cn('flex items-start gap-2 text-sm', view.support.className, view.support.box)}>
            <FontAwesomeIcon icon={view.support.icon} className={cn('mt-0.5', view.support.iconClassName)} aria-hidden="true" />
            <span>{view.support.text}</span>
          </p>
          {state === 'locked' && unlockAt > 0 && (
            <div aria-hidden="true" className="mt-1 h-1.5 w-full overflow-hidden rounded-full bg-muted">
              <div className="h-full rounded-full bg-primary" style={{ width: `${progress}%` }} />
            </div>
          )}
        </div>
      )}

      {referralLocked && (
        <p id={lockedNoteId} className="flex items-start gap-2 rounded-md bg-surface-2 px-3 py-2.5 text-sm text-foreground">
          <FontAwesomeIcon icon={faCircleInfo} className="mt-0.5 text-muted-foreground" aria-hidden="true" />
          <span>{t('entryMethod.referral.lockedNote')}</span>
        </p>
      )}

      {isReferral && state === 'closed' && referralCount > 0 && (
        <ReferralCounter count={referralCount} limit={referralLimit} />
      )}

      {/* Bloqueada / encerrada: the "Convites enviados" list stays (§34.3). */}
      {isEmailInvite && !showsInvite && !isPreview && (
        <InviteList invites={invites} timezone={timezone} idPrefix={`em-${entry.entryMethodId}`} />
      )}
    </>
  );

  if (compact) {
    const linkTask = isLinkKind(kind);
    const expandable = isCompactExpandable(entry, joined);
    // The link action stays on the row (same click as the comfortable button), registered only.
    const showsInlineAction = linkTask && joined && isAvailable && !blockedByEmail;
    const tone = isDone ? 'done' : isMandatoryStart ? 'mandatory' : 'available';

    /**
     * State on the row: done ("Concluída", "Feita hoje · volte amanhã"), in review, or a short lock
     * reason (the long sentence stays in the panel). A visitor is not "waiting for the mandatory
     * ones" yet: the section header already says to sign up.
     */
    const rowState = ((): { icon: IconDefinition; text: string; done: boolean } | null => {
      if (isDone) {
        const text = state === 'doneToday' ? t('entryMethod.state.doneTodayRow') : t(view.labelKey ?? 'entryMethod.state.done');
        return { icon: faCheck, text, done: true };
      }
      if (state === 'pending') return { icon: faHourglassHalf, text: t('entryMethod.state.pending'), done: false };
      if (state === 'waitingMandatory' && !blockedByEmail) {
        return joined ? { icon: faLock, text: t('entryMethod.state.waitingMandatoryRow'), done: false } : null;
      }
      if (state === 'locked' && !blockedByEmail) {
        return { icon: faLock, text: t('entryMethod.state.lockedRow', { count: pointsToUnlock }), done: false };
      }
      if (view.tone === 'blocked' && view.support) return { icon: view.support.icon, text: view.support.text, done: false };
      return null;
    })();

    // Short verb on the row ("Curtir", "Inscrever-se", "Visitar"; §6.4) so the title keeps its width;
    // the rest of the CTA stays in the accessible name, which starts with the visible text (2.5.3).
    const ctaWords = ctaLabel.trim().split(/\s+/);
    const ctaShort = ctaWords[0] ?? ctaLabel;
    const ctaRest = ctaWords.length > 1 ? ` ${ctaWords.slice(1).join(' ')}` : '';

    // Row badges are a size smaller than `Badge` (20 px tall) so the row stays ≈ 72 px (§6.4).
    const rowBadge = 'inline-flex items-center gap-1 whitespace-nowrap rounded-full px-2 py-0.5 text-xs font-semibold';

    const head = (
      <>
        {tile('size-10 text-lg')}
        <span className="block min-w-0 flex-1">
          <span id={titleId} className="line-clamp-2 break-words font-semibold leading-snug">{entry.title}</span>
          <span className="mt-1 flex flex-wrap items-center gap-1.5">
            {rowState?.done ? (
              <span className="inline-flex items-center gap-1 text-xs font-semibold text-success">
                <FontAwesomeIcon icon={rowState.icon} aria-hidden="true" />
                {rowState.text}
              </span>
            ) : (
              <span
                className={cn(
                  rowBadge,
                  'bg-accent font-display tabular-nums text-accent-foreground',
                  popped && 'motion-safe:animate-pop-in',
                )}
              >
                {pointsText}
              </span>
            )}
            {entry.mandatory && !isDone && (
              // Solid fill: the organizer color is never used as text (tokens.md §8.3).
              <span className={cn(rowBadge, 'bg-primary text-primary-foreground')}>
                <FontAwesomeIcon icon={faAsterisk} aria-hidden="true" />
                {t('entryMethod.state.mandatory')}
              </span>
            )}
            {entry.daily && state !== 'doneToday' && (
              <span className={cn(rowBadge, 'bg-info-subtle text-info')}>
                <FontAwesomeIcon icon={faRotate} aria-hidden="true" />
                {t('entryMethod.state.daily')}
              </span>
            )}
            {rowState && !rowState.done && (
              <span className="inline-flex items-center gap-1 text-xs text-muted-foreground">
                <FontAwesomeIcon icon={rowState.icon} aria-hidden="true" />
                {rowState.text}
              </span>
            )}
          </span>
        </span>
      </>
    );

    return (
      <article aria-labelledby={titleId} className={compactRowClasses(tone)}>
        <div className="flex items-center">
          {expandable ? (
            <h3 className="min-w-0 flex-1 font-sans text-base">
              <button
                id={toggleId}
                type="button"
                aria-expanded={isExpanded}
                aria-controls={bodyId}
                onClick={toggleExpanded}
                className="flex min-h-16 w-full items-center gap-3 rounded-lg p-3 text-left focus-ring"
              >
                {head}
                <FontAwesomeIcon
                  icon={faChevronDown}
                  className={cn(
                    'shrink-0 text-sm text-muted-foreground transition-transform duration-150 motion-reduce:transition-none',
                    isExpanded && 'rotate-180',
                  )}
                  aria-hidden="true"
                />
              </button>
            </h3>
          ) : (
            <h3 className="flex min-h-16 min-w-0 flex-1 items-center gap-3 p-3 font-sans text-base">{head}</h3>
          )}
          {showsInlineAction && (
            <button
              id={actionId}
              ref={buttonRef}
              type="button"
              aria-disabled={mode === 'live' && !interactive ? true : undefined}
              aria-busy={loading || undefined}
              onClick={handleClick}
              className={inlineActionClasses(loading, !interactive)}
            >
              {loading && <Spinner size="sm" decorative />}
              <span>
                {loading ? t('entryMethod.state.registering') : ctaShort}
                {!loading && (
                  <span className="sr-only">
                    {ctaRest}
                    {platformSuffix}
                    {': '}
                    {t('entryMethod.state.actionDetails', { title: entry.title, count: entry.points })}
                    {opensTab && ` ${t('shared.opensNewTab')}`}
                  </span>
                )}
              </span>
              {!loading && entry.url && <FontAwesomeIcon icon={faArrowUpRightFromSquare} className="text-xs" aria-hidden="true" />}
            </button>
          )}
        </div>
        {expandable && (
          // Always mounted: closing keeps what was typed (FR-009); `hidden` keeps it out of the tree.
          <div id={bodyId} hidden={!isExpanded} className="@container/task flex flex-col gap-3 border-t border-border p-3">
            {linkTask
              ? <p className="whitespace-pre-line break-words text-sm text-muted-foreground">{entry.description}</p>
              : bodyContent}
          </div>
        )}
      </article>
    );
  }

  return (
    <article
      aria-labelledby={titleId}
      className={cn(
        'flex flex-col gap-3 rounded-lg p-4 shadow-sm',
        isDone ? 'border border-success/30 bg-success-subtle' : 'bg-surface',
        !isDone && (isMandatoryStart ? 'border-2 border-primary' : 'border border-border'),
      )}
    >
      <div className="flex items-start gap-3">
        {tile('size-11 text-xl')}
        <div className="flex min-w-0 flex-1 flex-col gap-1.5">
          <h3 id={titleId} className="break-words font-sans text-base font-semibold">{entry.title}</h3>
          {showDescription && (
            <p className="break-words text-sm text-muted-foreground">{entry.description}</p>
          )}
          {(entry.mandatory || entry.daily) && (
            <div className="flex flex-wrap gap-1.5">
              {entry.mandatory && mandatoryBadge}
              {entry.daily && dailyBadge}
            </div>
          )}
        </div>
        <Badge variant="points" className={cn('shrink-0', popped && 'motion-safe:animate-pop-in')}>
          {pointsText}
        </Badge>
      </div>

      {bodyContent}
    </article>
  );
};

export default EntryMethodCard;
