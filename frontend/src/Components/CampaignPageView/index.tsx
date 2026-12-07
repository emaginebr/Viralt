import type { Ref } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faArrowTrendUp, faArrowUpRightFromSquare, faCopy, faEnvelope, faFileContract, faHourglassHalf,
} from '@fortawesome/free-solid-svg-icons';
import { faWhatsapp, faYoutube } from '@fortawesome/free-brands-svg-icons';
import type { CampaignInfo } from '../../types/campaign';
import type { PrizeInfo } from '../../types/prize';
import type { EntryMethodData } from '../../types/campaignEntry';
import type { LeaderboardEntry } from '../../Services/publicService';
import type { EntryCompletionInput, EntryMethodStateResult } from '../../Services/entryMethodState';
import { getEntryActionKind } from '../../Services/entryActionCatalog';
import { resolveImageSrc } from '../../Services/imageUrl';
import { BG_PANEL_CLASSES, campaignBackgroundSrc } from '../CampaignBackground';
import EntryMethodCard, { type EntryMethodCardProps } from '../EntryMethodCard';
import PrizeCard from '../PrizeCard';
import CountdownTimer from '../CountdownTimer';
import LeaderboardTable from '../LeaderboardTable';
import CampaignJoinForm from '../CampaignJoinForm';
import { CampaignStatusBadge } from '../CampaignStatusBadge';
import { getYoutubeEmbedUrl } from '../campaignTheme';
import BrandLogo from '../BrandLogo';
import { BOLD_MARK, EmailNoticeBanner, withBoldValue } from '../EmailConfirmationBanner';
import { Alert, Button, Input, buttonClasses, cn } from '../ui';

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

/**
 * Body of the public campaign page (`/c/:slug`), shared with the builder preview (research R11).
 * Pure: everything comes from props. One centered column at every width, in this order: hero →
 * status and countdown → registration or progress → tasks → prizes → ranking → terms
 * (docs/design/entry-methods.md §6).
 *
 * Inside the 375 px preview frame the viewport is still the desktop one, so this component only
 * uses container queries (`@container/page`, `@sm/page:`), never `sm:`/`md:`/`lg:`, and nothing
 * `fixed`, `sticky`, `min-h-dvh` or `h-screen` (§4.1).
 */
const CampaignPageView = ({
  mode,
  campaign,
  prizes,
  entryMethods,
  entryStates,
  participant,
  leaderboard,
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
  const { t } = useTranslation();
  const isPreview = mode === 'preview';
  const id = (name: string): string => `${idPrefix}${name}`;
  const { registered, totalPoints, completedCount, referralLink } = participant;
  // §35.4: notice for a registered participant with e-mail, not confirmed yet, in a campaign that
  // requires it (without e-mail the cards explain EMAIL_REQUIRED instead).
  const showsEmailNotice = !isPreview && registered && !!campaign.requireEmailVerification
    && emailVerified === false && participantHasEmail;

  const youtubeEmbed = getYoutubeEmbedUrl(campaign.youtubeUrl);
  // Cover by its resolved URL (`topImageUrl`); a legacy link still works, a bare key never is a src.
  const coverSrc = resolveImageSrc(campaign.topImageUrl, campaign.topImage);
  // With a background image no text sits on it: the sections become solid panels (§24.3).
  const hasBg = !!campaignBackgroundSrc(campaign);
  const panel = hasBg ? BG_PANEL_CLASSES : undefined;
  const shareText = referralLink ? t('public.share_message', { link: referralLink }) : '';
  const showActions = isPreview || registered || entryMethods.length > 0;
  const showStatus = !!campaign.endTime;
  // With a referral task, its card is the only place of the link (components.md §31.2): the
  // "Indique amigos" block of the success panel goes away.
  const hasReferralTask = entryMethods.some((entry) => getEntryActionKind(entry.entryType) === 'referral');
  const cardCampaign = {
    title: campaign.title,
    endTime: campaign.endTime,
    timezone: campaign.timezone,
    url: campaignUrl,
  };

  return (
    <div className="@container/page flex flex-col gap-8">
      {/* 1. Hero */}
      {/* Always the dark set: light text over the scrim or the surface-2 fallback, in any campaign tone. */}
      <section aria-labelledby={id('campaign-title')} data-tone="dark">
        <div className="relative isolate overflow-hidden rounded-xl bg-surface-2 text-foreground shadow-md">
          {coverSrc ? (
            <>
              <img src={coverSrc} alt="" className="absolute inset-0 -z-10 size-full object-cover" />
              <div
                aria-hidden="true"
                className="absolute inset-0 -z-10 bg-linear-to-b from-overlay/10 via-overlay/70 to-overlay/90"
              />
            </>
          ) : (
            <BrandLogo
              variant="mark"
              alt=""
              className="pointer-events-none absolute right-5 top-5 -z-10 h-10"
            />
          )}
          <div className="flex min-h-72 flex-col justify-end gap-3 p-5 @sm/page:min-h-80 @sm/page:p-6">
            <div className="flex flex-wrap items-center gap-2">
              <CampaignStatusBadge status={campaign.status} hideUnknown />
            </div>
            <h1 id={id('campaign-title')} className="break-words font-display text-3xl font-bold @sm/page:text-4xl">
              {campaign.title || (isPreview ? <span className="opacity-80">{t('campaignBuilder.preview.titlePlaceholder')}</span> : null)}
            </h1>
            {campaign.description && <p className="max-w-prose break-words text-base">{campaign.description}</p>}
          </div>
        </div>
      </section>

      {/* Campaign video (after the hero, before the status) */}
      {youtubeEmbed && (
        <section aria-label={t('public.video_title')}>
          <div className="aspect-video overflow-hidden rounded-xl border border-border bg-surface-2 shadow-md">
            {isPreview ? (
              <div className="grid size-full place-items-center text-muted-foreground" aria-hidden="true">
                <FontAwesomeIcon icon={faYoutube} className="text-4xl" />
              </div>
            ) : (
              <iframe src={youtubeEmbed} title={t('public.video_title')} allowFullScreen className="size-full border-0" />
            )}
          </div>
        </section>
      )}

      {/* 2. Status and countdown */}
      {showStatus && (
        <section
          aria-labelledby={id('countdown-title')}
          className={cn('rounded-lg border border-border bg-surface p-5', hasBg ? 'shadow-md' : 'shadow-sm')}
        >
          <h2 id={id('countdown-title')} className="mb-3 flex items-center gap-2 font-sans text-sm font-semibold">
            <FontAwesomeIcon icon={faHourglassHalf} className="text-link" aria-hidden="true" />
            {t('public.ends_in')}
          </h2>
          {campaign.endTime && <CountdownTimer endDate={campaign.endTime} />}
          {campaign.totalParticipants > 0 && (
            <p className="mt-3 text-sm text-muted-foreground">
              <b className="font-semibold text-foreground tabular-nums">{campaign.totalParticipants.toLocaleString()}</b>{' '}
              {t('public.participants_suffix')}
            </p>
          )}
        </section>
      )}

      {/* 3. Registration, or the participant's progress */}
      {!registered ? (
        <section
          id={id('join')}
          ref={joinSectionRef}
          aria-labelledby={id('join-title')}
          className="brand-edge rounded-lg p-5 text-surface-foreground shadow-pop @sm/page:p-6"
        >
          <h2 id={id('join-title')} className="font-display text-2xl font-bold">{t('public.join_title')}</h2>
          <p className="mb-5 mt-1 text-sm text-muted-foreground">{t('public.join_required_note')}</p>
          <CampaignJoinForm
            campaign={campaign}
            refToken={refToken}
            onRegistered={isPreview ? noop : onRegistered}
            idPrefix={id('join')}
            labelledBy={id('join-title')}
          />
        </section>
      ) : (
        <section aria-labelledby={id('success-title')} className="brand-edge rounded-lg text-surface-foreground shadow-pop">
          <div className="rounded-t-[calc(var(--radius-lg)-2px)] bg-success-subtle p-5 text-center @sm/page:p-6">
            <span
              aria-hidden="true"
              className="mx-auto grid size-14 place-items-center rounded-full bg-accent text-2xl text-accent-foreground shadow-pop-sm motion-safe:animate-rise-in"
            >
              <FontAwesomeIcon icon={faArrowTrendUp} />
            </span>
            <h2 id={id('success-title')} ref={successTitleRef} tabIndex={-1} className="mt-3 font-display text-2xl font-bold focus:outline-none">
              {t('public.success_title')}
            </h2>
            <p className="mt-1 text-sm">{t('public.success_description')}</p>
          </div>
          <div className="perforation mx-5" />
          <div className="flex flex-wrap items-center justify-between gap-4 p-5 @sm/page:px-6">
            <div>
              <p className="text-sm text-muted-foreground">{t('public.points_label')}</p>
              <p className="font-display text-4xl font-bold tabular-nums text-gradient-brand">
                {t('public.points_value', { count: totalPoints })}
              </p>
            </div>
            <p className="max-w-48 text-sm text-muted-foreground @sm/page:text-right">{t('public.points_hint')}</p>
          </div>

          {referralLink && !hasReferralTask && (
            <div className="border-t border-border p-5 @sm/page:px-6">
              <h3 className="font-sans text-sm font-semibold">{t('public.refer_title')}</h3>
              <p className="mb-2 mt-1 text-sm text-muted-foreground">{t('public.refer_description')}</p>
              <Input
                id={id('ref-link')}
                label={t('public.referral_link_label')}
                hideLabel
                readOnly
                value={referralLink}
                className="font-mono text-sm"
                onFocus={(e) => e.currentTarget.select()}
                rightAddon={
                  <Button
                    variant="outline"
                    size="sm"
                    leftIcon={<FontAwesomeIcon icon={faCopy} aria-hidden="true" />}
                    onClick={() => onCopyLink?.(referralLink)}
                  >
                    {t('public.copy_link')}
                  </Button>
                }
              />
              <div className="mt-3 grid grid-cols-2 gap-2">
                <a
                  href={`https://wa.me/?text=${encodeURIComponent(shareText)}`}
                  target="_blank"
                  rel="noopener noreferrer"
                  className={buttonClasses({ variant: 'outline', size: 'sm' })}
                >
                  <FontAwesomeIcon icon={faWhatsapp} aria-hidden="true" />
                  {t('public.share_whatsapp')}
                  <span className="sr-only"> {t('shared.opensNewTab')}</span>
                </a>
                <a
                  href={`mailto:?subject=${encodeURIComponent(campaign.title)}&body=${encodeURIComponent(shareText)}`}
                  target="_blank"
                  rel="noopener noreferrer"
                  className={buttonClasses({ variant: 'outline', size: 'sm' })}
                >
                  <FontAwesomeIcon icon={faEnvelope} aria-hidden="true" />
                  {t('public.share_email')}
                </a>
              </div>
            </div>
          )}
        </section>
      )}

      {/* 4. Tasks (entry actions) */}
      {showActions && (
        <section aria-labelledby={id('actions-title')} className={panel}>
          <div className="flex flex-wrap items-end justify-between gap-2">
            <h2 id={id('actions-title')} className="font-display text-2xl font-bold">{t('public.actions_title')}</h2>
            {entryMethods.length > 0 && (
              <p className="text-sm text-muted-foreground">
                {registered
                  ? t('public.actions_progress', { done: completedCount, total: entryMethods.length })
                  : t('public.actions_locked_hint')}
              </p>
            )}
          </div>
          {showsEmailNotice && (
            <EmailNoticeBanner
              idPrefix={id('email-notice')}
              variant="public"
              className="mt-4"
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
            <Alert variant="info" className="mt-4">{t('entryMethod.mandatoryFirst')}</Alert>
          )}
          {entryMethods.length === 0 ? (
            isPreview ? (
              <p className="mt-4 rounded-lg border-2 border-dashed border-input px-4 py-6 text-center text-sm text-muted-foreground">
                {t('campaignBuilder.preview.emptyTasks')}
              </p>
            ) : (
              <p className="mt-4 text-muted-foreground">{t('public.actions_empty')}</p>
            )
          ) : (
            <ul className="mt-4 flex flex-col gap-3">
              {entryMethods.map((entry) => {
                const entryState = entryStates.get(entry.entryMethodId);
                return (
                  <li key={entry.entryMethodId}>
                    <EntryMethodCard
                      entry={entry}
                      mode={mode}
                      state={entryState?.state ?? 'available'}
                      pointsToUnlock={entryState?.pointsMissing ?? 0}
                      joined={registered}
                      loading={completingId === entry.entryMethodId}
                      campaign={cardCampaign}
                      completionValue={completionValues?.get(entry.entryMethodId) ?? null}
                      completions={isPreview ? undefined : completions}
                      referralLink={isPreview ? null : referralLink}
                      participantEmail={isPreview ? null : participantEmail}
                      onComplete={isPreview ? undefined : onCompleteEntry}
                      onSubmitFile={isPreview ? undefined : onSubmitEntryFile}
                      onJoinFirst={isPreview ? undefined : onJoinFirst}
                      participantHasEmail={isPreview ? true : participantHasEmail}
                      emailVerified={isPreview ? null : emailVerified}
                      requireEmailVerification={!!campaign.requireEmailVerification}
                      invites={isPreview ? undefined : invites}
                      onSendConfirmation={isPreview ? undefined : onSendConfirmation}
                      onEmailConfirmedElsewhere={isPreview ? undefined : onEmailConfirmedElsewhere}
                      onEmailRequired={isPreview ? undefined : onEmailRequired}
                      onInviteFriends={isPreview ? undefined : onInviteFriends}
                    />
                  </li>
                );
              })}
            </ul>
          )}
        </section>
      )}

      {/* 5. Prizes (one column) */}
      {prizes.length > 0 && (
        <section aria-labelledby={id('prizes-title')} className={panel}>
          <h2 id={id('prizes-title')} className="font-display text-2xl font-bold">{t('public.prizes_title')}</h2>
          <ul className="mt-4 flex flex-col gap-5">
            {prizes.map((prize, index) => (
              <li key={prize.prizeId}>
                <PrizeCard prize={prize} position={index + 1} />
              </li>
            ))}
          </ul>
        </section>
      )}

      {/* 6. Ranking */}
      {leaderboard.length > 0 && (
        <section aria-labelledby={id('lb-title')} className={panel}>
          <h2 id={id('lb-title')} className="mb-4 font-display text-2xl font-bold">{t('public.leaderboard_title')}</h2>
          <LeaderboardTable entries={leaderboard} />
        </section>
      )}

      {/* 7. Terms */}
      {campaign.termsUrl && (
        <section
          aria-labelledby={id('terms-title')}
          className={cn('rounded-lg border border-border bg-surface p-5', hasBg && 'shadow-md')}
        >
          <h2 id={id('terms-title')} className="flex items-center gap-2 font-display text-lg font-bold">
            <FontAwesomeIcon icon={faFileContract} className="text-muted-foreground" aria-hidden="true" />
            {t('public.terms')}
          </h2>
          <a
            href={campaign.termsUrl}
            target="_blank"
            rel="noopener noreferrer"
            className="mt-1 inline-flex min-h-11 items-center gap-2 break-all rounded-sm font-semibold text-link underline underline-offset-2 hover:text-link-hover focus-ring"
          >
            {t('public.terms_read')}
            <FontAwesomeIcon icon={faArrowUpRightFromSquare} aria-hidden="true" />
            <span className="sr-only"> {t('shared.opensNewTab')}</span>
          </a>
        </section>
      )}
    </div>
  );
};

export default CampaignPageView;
