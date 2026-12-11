import { useCallback, useRef, useState, type Ref } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faArrowUpRightFromSquare, faChevronDown, faChevronUp, faFileContract,
} from '@fortawesome/free-solid-svg-icons';
import type { CampaignInfo } from '../../types/campaign';
import type { PrizeInfo } from '../../types/prize';
import type { EntryMethodData } from '../../types/campaignEntry';
import type { LeaderboardEntry, PublicWinner } from '../../Services/publicService';
import {
  CLOSED_CAMPAIGN_STATUSES, DONE_STATES, type EntryCompletionInput, type EntryMethodStateResult,
} from '../../Services/entryMethodState';
import { getEntryActionKind } from '../../Services/entryActionCatalog';
import { parseUtcDate } from '../../Services/apiHelpers';
import { formatInstant } from '../../Services/calendarLinks';
import { getPageBand, useContainerWidth, type PageBand } from '../../hooks/useContainerWidth';
import { BG_PANEL_CLASSES, campaignBackgroundSrc } from '../CampaignBackground';
import type { EntryMethodCardProps } from '../EntryMethodCard';
import PrizeListItem from '../PrizeListItem';
import LeaderboardTable from '../LeaderboardTable';
import CampaignJoinForm from '../CampaignJoinForm';
import { BOLD_MARK, EmailNoticeBanner, withBoldValue } from '../EmailConfirmationBanner';
import { Alert, cn, textLinkClasses } from '../ui';
import CampaignHero, { type HeroCountdown } from './CampaignHero';
import ProgressCard from './ProgressCard';
import TaskList, { type TaskCardProps, type TaskListHandle } from './TaskList';
import StickyBar from './StickyBar';
import ClosedNotice from './ClosedNotice';
import WinnerList from './WinnerList';
import BrandPublicCard from './BrandPublicCard';
import { hasBrandPublicDetails } from '../../Services/brandTarget';
import { assignRef, focusFirstField, scrollAndFocus } from './pageFocus';

export type CampaignPageViewMode = 'live' | 'preview';

/** Participant side of the page (a visitor is `registered: false`). */
export interface CampaignPageParticipant {
  registered: boolean;
  /** Current total of points */
  totalPoints: number;
  /** Entry actions completed at least once */
  completedCount: number;
  /** `?ref=` link with the public referral code (never the secret token) */
  referralLink: string | null;
}

export interface CampaignPageViewProps {
  /** `preview`: no request, no side effect; the container of the preview makes it `inert`. */
  mode: CampaignPageViewMode;
  campaign: CampaignInfo;
  prizes: PrizeInfo[];
  /** Entry actions in display order */
  entryMethods: EntryMethodData[];
  /** State of each entry action by `entryMethodId` (missing = `available`) */
  entryStates: ReadonlyMap<number, EntryMethodStateResult>;
  participant: CampaignPageParticipant;
  leaderboard: LeaderboardEntry[];
  /** Winners of an ended campaign: shown in place of the ranking when there is at least one. */
  winners?: readonly PublicWinner[];
  /** Client id of the participant (marks "(você)" in the ranking); null when unknown. */
  currentClientId?: number | null;
  /** Some mandatory action is still pending (shows the "start with the mandatory ones" hint) */
  pendingMandatory: boolean;
  /** Participation open now (published, in period, not ended/paused) */
  campaignOpen: boolean;
  /** Entry action whose credit is running */
  completingId?: number | null;
  /** Public referral code of the `?ref=` link */
  refToken?: string | null;
  /** Prefix of every element id (the preview lives inside the builder page). */
  idPrefix?: string;
  joinSectionRef?: Ref<HTMLElement>;
  successTitleRef?: Ref<HTMLHeadingElement>;
  /** Latest answer kept by the server per task (recap of a done question/code/wallet card). */
  completionValues?: ReadonlyMap<number, string>;
  /** Public page link of the campaign (goes in the "Adicionar à agenda" event). */
  campaignUrl?: string | null;
  /** `email` = the address typed at sign-up (in memory only), or null when left empty. */
  onRegistered?: (token: string, referralCode: string | null, email: string | null) => void;
  /** Credits a task; the answer actions pass `entryValue` and read the outcome (inline errors). */
  onCompleteEntry?: EntryMethodCardProps['onComplete'];
  /** Upload (5) / purchase (16): sends the file (feature 009). */
  onSubmitEntryFile?: EntryMethodCardProps['onSubmitFile'];
  /** Every row of the participant (`myEntries`): submissions in review/rejected and referrals. */
  completions?: readonly EntryCompletionInput[];
  /** Participant e-mail, when known (newsletter note). */
  participantEmail?: string | null;
  onJoinFirst?: () => void;
  onCopyLink?: (link: string) => void;
  // --- Feature 010: e-mail confirmation and invites (components.md §34–§35.4) ---
  /** False when the participant registered without e-mail. */
  participantHasEmail?: boolean;
  /** `myParticipant.emailVerified`; null while unknown */
  emailVerified?: boolean | null;
  /** `myInvites` (e-mail invite card) */
  invites?: EntryMethodCardProps['invites'];
  onSendConfirmation?: EntryMethodCardProps['onSendConfirmation'];
  onEmailConfirmedElsewhere?: () => void;
  onEmailRequired?: () => void;
  onInviteFriends?: EntryMethodCardProps['onInviteFriends'];
}

const noop = (): void => undefined;

/** Campaign `status` 4 = Paused (CampaignStatusBadge). */
const STATUS_PAUSED = 4;

/** Rows shown before "Ver todos" in prizes and ranking: 3 in one column, 5 in two (§9.4, §9.5). */
const LIST_LIMIT: Record<PageBand, number> = { compact: 3, split: 5, 'split-wide': 5 };

/**
 * Body of the public campaign page (`/c/:slug`), shared with the builder preview (research R11).
 * Pure: everything comes from props. One grid with a fixed DOM order at every width — hero →
 * registration/progress → tasks → prizes → ranking → terms → mobile bar — so reading and tab
 * order never change (docs/design/campaign-page-layout.md §4). From 896 px of container
 * (`@4xl/page:`) the side column (`<aside>`) sits next to the main one; nothing is reordered.
 *
 * Inside the 375 px preview frame the viewport is still the desktop one, so this component only
 * uses container queries (`@container/page`, `@…/page:`), never `sm:`/`md:`/`lg:`, and nothing
 * `fixed`, `min-h-dvh` or `h-screen`; `sticky` only for the mobile bar (§8). The preview is always
 * the `compact` band, with no bar and no observer.
 */
const CampaignPageView = ({
  mode,
  campaign,
  prizes,
  entryMethods,
  entryStates,
  participant,
  leaderboard,
  winners = [],
  currentClientId = null,
  pendingMandatory,
  campaignOpen,
  completingId = null,
  refToken = null,
  idPrefix = '',
  joinSectionRef,
  successTitleRef,
  completionValues,
  campaignUrl = null,
  onRegistered = noop,
  onCompleteEntry,
  onSubmitEntryFile,
  completions = [],
  participantEmail = null,
  onJoinFirst,
  onCopyLink,
  participantHasEmail = true,
  emailVerified = null,
  invites,
  onSendConfirmation,
  onEmailConfirmedElsewhere,
  onEmailRequired,
  onInviteFriends,
}: CampaignPageViewProps) => {
  const { t, i18n } = useTranslation();
  const isPreview = mode === 'preview';
  const id = useCallback((name: string): string => `${idPrefix}${name}`, [idPrefix]);
  const { registered, totalPoints, completedCount, referralLink } = participant;

  // Band by the width of this container (never the viewport); the preview is always `compact`.
  const { ref: pageRef, width } = useContainerWidth();
  const band: PageBand = isPreview ? 'compact' : getPageBand(width);
  const listLimit = LIST_LIMIT[band];

  const [showAllPrizes, setShowAllPrizes] = useState(false);
  /** Registration or progress card: anchor of the mobile bar. */
  const [anchor, setAnchor] = useState<HTMLElement | null>(null);
  const joinElementRef = useRef<HTMLElement | null>(null);
  const prizesRef = useRef<HTMLElement>(null);
  const taskListRef = useRef<TaskListHandle>(null);

  const joinRef = useCallback((node: HTMLElement | null): void => {
    joinElementRef.current = node;
    assignRef(joinSectionRef, node);
    setAnchor(node);
  }, [joinSectionRef]);
  const progressRef = useCallback((node: HTMLElement | null): void => setAnchor(node), []);

  const focusJoin = useCallback((): void => focusFirstField(joinElementRef.current), []);
  const focusPrizes = useCallback((): void => scrollAndFocus(prizesRef.current), []);
  const openNextTask = useCallback((): void => taskListRef.current?.openNext(), []);

  // Campaign state (§7). The preview always shows an open campaign, as before.
  const startMs = parseUtcDate(campaign.startTime);
  const closedByStatus = CLOSED_CAMPAIGN_STATUSES.has(campaign.status);
  const scheduled = !isPreview && !campaignOpen && !closedByStatus && Number.isFinite(startMs) && startMs > Date.now();
  const closed = !isPreview && !campaignOpen && !scheduled;
  const paused = campaign.status === STATUS_PAUSED;
  const endMs = parseUtcDate(campaign.endTime);
  const endLabel = Number.isFinite(endMs)
    ? formatInstant(endMs, campaign.timezone, i18n.language, { day: '2-digit', month: '2-digit', year: 'numeric' })
    : null;
  const countdown: HeroCountdown = {
    show: !!campaign.endTime || scheduled || closed,
    ended: closed,
    startDate: scheduled ? campaign.startTime : null,
  };

  // §35.4: notice for a registered participant with e-mail, not confirmed yet, in a campaign that
  // requires it (without e-mail the cards explain EMAIL_REQUIRED instead).
  const showsEmailNotice = !isPreview && registered && !!campaign.requireEmailVerification
    && emailVerified === false && participantHasEmail;

  // With a background image no text sits on it: the sections become solid panels (§24.3).
  const hasBg = !!campaignBackgroundSrc(campaign);
  const sideCard = cn('rounded-xl border border-border bg-surface p-4 @sm/page:p-5', hasBg ? 'shadow-md' : 'shadow-sm');
  // With a referral task, its card is the only place of the link (components.md §31.2).
  const hasReferralTask = entryMethods.some((entry) => getEntryActionKind(entry.entryType) === 'referral');
  const stateOf = (entry: EntryMethodData) => entryStates.get(entry.entryMethodId)?.state ?? 'available';
  const allDone = registered && entryMethods.length > 0 && entryMethods.every((entry) => DONE_STATES.has(stateOf(entry)));
  const hasDaily = entryMethods.some((entry) => entry.daily);
  // A visitor of a closed campaign has nothing to do: no task section (§7).
  const showsTasks = (isPreview || registered || entryMethods.length > 0) && !(closed && !registered);
  const showsBar = !isPreview && campaignOpen && (registered ? !allDone && entryMethods.length > 0 : true);
  const totalUnits = prizes.reduce((sum, prize) => sum + (prize.quantity || 0), 0);
  // Ended campaign with a draw: the winners take the place of the ranking (§7). Never in preview.
  const showsWinners = !isPreview && closed && winners.length > 0;
  // Feature 014: "Quem promove" (brands.md §10.2), when the brand has public data.
  const showsBrand = hasBrandPublicDetails(campaign.brand);
  const hasAside = prizes.length > 0 || leaderboard.length > 0 || showsWinners || showsBrand || !!campaign.termsUrl;

  const cardCampaign = {
    title: campaign.title,
    endTime: campaign.endTime,
    timezone: campaign.timezone,
    url: campaignUrl,
  };

  const getCardProps = (entry: EntryMethodData): TaskCardProps => {
    const entryState = entryStates.get(entry.entryMethodId);
    return {
      entry,
      mode,
      state: entryState?.state ?? 'available',
      pointsToUnlock: entryState?.pointsMissing ?? 0,
      joined: registered,
      loading: completingId === entry.entryMethodId,
      campaign: cardCampaign,
      completionValue: completionValues?.get(entry.entryMethodId) ?? null,
      completions: isPreview ? undefined : completions,
      referralLink: isPreview ? null : referralLink,
      participantEmail: isPreview ? null : participantEmail,
      onComplete: isPreview ? undefined : onCompleteEntry,
      onSubmitFile: isPreview ? undefined : onSubmitEntryFile,
      onJoinFirst: isPreview ? undefined : onJoinFirst,
      participantHasEmail: isPreview ? true : participantHasEmail,
      emailVerified: isPreview ? null : emailVerified,
      requireEmailVerification: !!campaign.requireEmailVerification,
      invites: isPreview ? undefined : invites,
      onSendConfirmation: isPreview ? undefined : onSendConfirmation,
      onEmailConfirmedElsewhere: isPreview ? undefined : onEmailConfirmedElsewhere,
      onEmailRequired: isPreview ? undefined : onEmailRequired,
      onInviteFriends: isPreview ? undefined : onInviteFriends,
    };
  };

  const notices = (
    <>
      {showsEmailNotice && (
        <EmailNoticeBanner
          idPrefix={id('email-notice')}
          variant="public"
          className="mt-2"
          title={t('confirmEmail.publicBannerTitle')}
          text={participantEmail
            ? withBoldValue(t('confirmEmail.publicBannerText', { email: BOLD_MARK }), participantEmail)
            : t('confirmEmail.publicBannerTextNoValue')}
          texts={{
            resend: t('confirmEmail.publicResend'),
            resending: t('entryMethod.confirmEmail.sending'),
            resent: participantEmail
              ? t('confirmEmail.publicResent', { email: participantEmail })
              : t('confirmEmail.publicResentNoValue'),
            wait: (count) => t('entryMethod.confirmEmail.wait', { count }),
            availableIn: (time) => t('auth.confirmEmail.availableIn', { time }),
            ready: t('entryMethod.confirmEmail.ready'),
            limited: (time) => t('entryMethod.errors.CONFIRMATION_RATE_LIMITED', { time }),
            failed: t('entryMethod.errors.network'),
            announceSent: t('entryMethod.confirmEmail.announceResent', {
              email: participantEmail ?? t('entryMethod.confirmEmail.yourEmail'),
            }),
            announceWait: (count) => t('entryMethod.confirmEmail.announceWait', { count }),
          }}
          onResend={onSendConfirmation}
          onAlreadyConfirmed={onEmailConfirmedElsewhere}
        />
      )}
      {registered && pendingMandatory && campaignOpen && !showsEmailNotice && (
        // Compact one-line notice (§6.4): `px-3 py-2` override the Alert's `p-4` (shorthand first).
        <Alert variant="info" className="mt-2 px-3 py-2">{t('entryMethod.mandatoryFirst')}</Alert>
      )}
    </>
  );

  // 2. Registration, progress, or the closed/paused notice.
  const primaryCard = (() => {
    if (closed) {
      return (
        <ClosedNotice id={id} paused={paused} endLabel={endLabel} registered={registered} totalPoints={totalPoints} />
      );
    }
    if (registered) {
      return (
        <ProgressCard
          id={id}
          sectionRef={progressRef}
          titleRef={successTitleRef}
          totalPoints={totalPoints}
          done={completedCount}
          total={entryMethods.length}
          allDone={allDone}
          hasDaily={hasDaily}
          referralLink={referralLink}
          hasReferralTask={hasReferralTask}
          campaignTitle={campaign.title}
          onCopyLink={onCopyLink}
        />
      );
    }
    return (
      <section
        id={id('join')}
        ref={joinRef}
        aria-labelledby={id('join-title')}
        className="@container/join brand-edge scroll-mt-4 rounded-lg p-4 text-surface-foreground shadow-pop @sm/page:p-5"
      >
        <div className="flex flex-wrap items-baseline justify-between gap-x-3">
          <h2 id={id('join-title')} className="font-display text-xl font-bold @sm/page:text-2xl">{t('public.join_title')}</h2>
          <p className="text-xs text-muted-foreground">{t('public.join_required_note')}</p>
        </div>
        <div className="mt-2">
          <CampaignJoinForm
            campaign={campaign}
            refToken={refToken}
            onRegistered={isPreview ? noop : onRegistered}
            idPrefix={id('join')}
            labelledBy={id('join-title')}
          />
        </div>
      </section>
    );
  })();

  const prizesListId = id('prizes-list');

  return (
    <div ref={isPreview ? undefined : pageRef} className="@container/page" data-page-band={band}>
      <div
        className={cn(
          'mx-auto grid max-w-2xl gap-3 @sm/page:gap-4 @4xl/page:max-w-none @4xl/page:gap-6 @5xl/page:gap-8',
          hasAside && '@4xl/page:grid-cols-[minmax(0,1fr)_20rem] @5xl/page:grid-cols-[minmax(0,1fr)_24rem]',
        )}
      >
        {/* 1. Hero (both columns) */}
        <CampaignHero
          campaign={campaign}
          prizes={prizes}
          band={band}
          isPreview={isPreview}
          id={id}
          countdown={countdown}
          onPrizeTeaser={focusPrizes}
        />

        {/* Main column: registration/progress + tasks */}
        <div className="flex min-w-0 flex-col gap-3 @sm/page:gap-4 @4xl/page:gap-6">
          {primaryCard}
          {showsTasks && (
            <TaskList
              ref={taskListRef}
              id={id}
              entries={entryMethods}
              entryStates={entryStates}
              registered={registered}
              mode={mode}
              closed={closed}
              allDone={allDone}
              completedCount={completedCount}
              className={hasBg ? BG_PANEL_CLASSES : undefined}
              notices={notices}
              onJoinLink={focusJoin}
              getCardProps={getCardProps}
            />
          )}
        </div>

        {/* Side column (two columns) / continuation (one column): prizes, ranking, terms */}
        {hasAside && (
          <aside aria-label={t('public.aside_label')} className="flex min-w-0 flex-col gap-3 @sm/page:gap-4 @4xl/page:gap-6">
            {prizes.length > 0 && (
              <section
                id={id('prizes')}
                ref={prizesRef}
                tabIndex={-1}
                aria-labelledby={id('prizes-title')}
                className={cn(sideCard, 'scroll-mt-4 focus:outline-none')}
              >
                <div className="flex flex-wrap items-baseline justify-between gap-x-3">
                  <h2 id={id('prizes-title')} className="font-display text-xl font-bold">{t('public.prizes_title')}</h2>
                  <p className="text-xs text-muted-foreground">
                    {t('public.prizes_summary', {
                      prizes: t('public.prizes_count', { count: prizes.length }),
                      units: t('public.units_count', { count: totalUnits }),
                    })}
                  </p>
                </div>
                <ol id={prizesListId} className="mt-3 flex flex-col gap-2">
                  {prizes.map((prize, index) => (
                    <PrizeListItem
                      key={prize.prizeId}
                      prize={prize}
                      position={index + 1}
                      highlight={index === 0}
                      hidden={!showAllPrizes && index >= listLimit}
                    />
                  ))}
                </ol>
                {prizes.length > listLimit && (
                  <button
                    type="button"
                    aria-expanded={showAllPrizes}
                    aria-controls={prizesListId}
                    onClick={() => setShowAllPrizes((open) => !open)}
                    className={cn(textLinkClasses, 'mt-2 gap-2 text-sm')}
                  >
                    {showAllPrizes ? t('public.show_less') : t('public.prizes_show_all', { count: prizes.length })}
                    <FontAwesomeIcon icon={showAllPrizes ? faChevronUp : faChevronDown} className="text-xs" aria-hidden="true" />
                  </button>
                )}
              </section>
            )}

            {showsWinners && (
              <section aria-labelledby={id('winners-title')} className={sideCard}>
                <h2 id={id('winners-title')} className="font-display text-xl font-bold">{t('public.winners_title')}</h2>
                <WinnerList
                  winners={winners}
                  limit={listLimit}
                  currentClientId={registered ? currentClientId : null}
                  listId={id('winners-list')}
                />
              </section>
            )}

            {!showsWinners && leaderboard.length > 0 && (
              <section aria-labelledby={id('lb-title')} className={sideCard}>
                <div className="flex items-baseline justify-between gap-3">
                  <h2 id={id('lb-title')} className="font-display text-xl font-bold">{t('public.leaderboard_title')}</h2>
                  <span className="text-xs text-muted-foreground" aria-hidden="true">{t('leaderboard.points')}</span>
                </div>
                <LeaderboardTable
                  variant="compact"
                  entries={leaderboard}
                  limit={listLimit}
                  currentClientId={registered ? currentClientId : null}
                  listId={id('lb-list')}
                />
              </section>
            )}

            {showsBrand && (
              <BrandPublicCard
                brand={campaign.brand}
                idPrefix={id('aside')}
                className={hasBg ? 'shadow-md' : 'shadow-sm'}
              />
            )}

            {campaign.termsUrl && (
              <section
                aria-labelledby={id('terms-title')}
                className={cn(
                  'flex flex-wrap items-center justify-between gap-x-3 rounded-xl border border-border bg-surface px-4 py-2 @sm/page:px-5',
                  hasBg ? 'shadow-md' : 'shadow-sm',
                )}
              >
                <h2 id={id('terms-title')} className="flex items-center gap-2 font-sans text-sm font-semibold">
                  <FontAwesomeIcon icon={faFileContract} className="text-muted-foreground" aria-hidden="true" />
                  {t('public.terms')}
                </h2>
                <a
                  href={campaign.termsUrl}
                  target="_blank"
                  rel="noopener noreferrer"
                  className="inline-flex min-h-11 items-center gap-2 break-all rounded-sm text-sm font-semibold text-link underline underline-offset-2 hover:text-link-hover focus-ring"
                >
                  {t('public.terms_read')}
                  <FontAwesomeIcon icon={faArrowUpRightFromSquare} className="text-xs" aria-hidden="true" />
                  <span className="sr-only"> {t('shared.opensNewTab')}</span>
                </a>
              </section>
            )}
          </aside>
        )}

        {/* Mobile bar: last child of the grid, `sticky` (never `fixed`), live mode only */}
        {showsBar && (
          <StickyBar
            anchor={anchor}
            registered={registered}
            totalPoints={totalPoints}
            done={completedCount}
            total={entryMethods.length}
            onJoin={focusJoin}
            onNext={openNextTask}
          />
        )}
      </div>
    </div>
  );
};

export default CampaignPageView;
